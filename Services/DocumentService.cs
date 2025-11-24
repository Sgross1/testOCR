using Azure;
using Azure.AI.DocumentIntelligence;
using PayslipAnalyzer.Models;

namespace PayslipAnalyzer.Services;

// מידע על מילה עם מיקום
public class WordInfo
{
    public string Text { get; set; } = "";
    public float CenterX { get; set; }
    public float CenterY { get; set; }
}

public class DocumentService
{
    private readonly DocumentIntelligenceClient _client;
    private readonly ILogger<DocumentService> _logger;

    public DocumentService(IConfiguration configuration, ILogger<DocumentService> logger)
    {
        var key = configuration["Azure:DocumentIntelligence:Key"] 
            ?? throw new InvalidOperationException("Azure Key not configured");
        var endpoint = configuration["Azure:DocumentIntelligence:Endpoint"] 
            ?? throw new InvalidOperationException("Azure Endpoint not configured");

        _client = new DocumentIntelligenceClient(new Uri(endpoint), new AzureKeyCredential(key));
        _logger = logger;
    }

    /// <summary>
    /// מנתח תלוש שכר ומחלץ 7 שדות חיוניים
    /// </summary>
    public async Task<PayslipData> AnalyzePayslipAsync(Stream fileStream, string fileName)
    {
        _logger.LogInformation("מתחיל ניתוח תלוש: {FileName}", fileName);

        try
        {
            // שלח את הקובץ ל-Azure Document Intelligence
            using var memoryStream = new MemoryStream();
            await fileStream.CopyToAsync(memoryStream);
            memoryStream.Position = 0;
            
            var content = BinaryData.FromStream(memoryStream);
            
            var analyzeRequest = new AnalyzeDocumentContent()
            {
                Base64Source = content
            };
            
            var operation = await _client.AnalyzeDocumentAsync(
                WaitUntil.Completed,
                "prebuilt-read",  // מודל OCR בסיסי - מזהה טקסט ומיקומים
                analyzeRequest
            );

            var analyzeResult = operation.Value;
            _logger.LogInformation("הניתוח הושלם. נמצאו {Count} עמודים", analyzeResult?.Pages?.Count ?? 0);

            // חלץ את 7 השדות החיוניים
            var payslip = ExtractCriticalFields(analyzeResult);
            
            // שמור את כל הטקסט שזוהה למטרות דיבאג
            payslip.AdditionalFields["_rawText"] = GetAllText(analyzeResult);
            payslip.AdditionalFields["_kvPairsCount"] = analyzeResult.KeyValuePairs?.Count.ToString() ?? "0";
            
            return payslip;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "שגיאה בניתוח תלוש: {FileName}", fileName);
            throw;
        }
    }

    private PayslipData ExtractCriticalFields(AnalyzeResult result)
    {
        var payslip = new PayslipData();
        
        // חלץ את כל המילים עם מיקומים (BoundingBox)
        var wordsWithPosition = result.Pages
            .SelectMany(p => p.Words ?? [])
            .Select(w => new WordInfo 
            { 
                Text = w.Content?.Trim() ?? "",
                // חשב מרכז המילה מה-Polygon (4 נקודות)
                CenterX = w.Polygon != null && w.Polygon.Count >= 4 
                    ? (w.Polygon[0] + w.Polygon[2]) / 2 
                    : 0,
                CenterY = w.Polygon != null && w.Polygon.Count >= 4 
                    ? (w.Polygon[1] + w.Polygon[5]) / 2 
                    : 0
            })
            .Where(w => !string.IsNullOrEmpty(w.Text))
            .ToList();

        _logger.LogInformation("זוהו {Count} מילים בתלוש", wordsWithPosition.Count);

        // חיפוש לפי מיקום גיאוגרפי - המילה הקרובה ביותר מימין או מטה לכותרת
        
        // 1. שכר נטו - חפש "לתשלום" (במלבן השחור)
        payslip.NetSalary = FindValueByPosition(wordsWithPosition, "לתשלום", 
            w => decimal.TryParse(w.Replace(",", ""), out var d) && d > 500 ? d : (decimal?)null);

        // 2. מצב משפחתי  
        payslip.FamilyStatus = FindValueByPosition(wordsWithPosition, "משפחתי",
            w => (w == "נשואה" || w == "רווק" || w == "גרוש" || w == "אלמן") ? w : null);

        // 3. ילדים
        payslip.Children = FindValueByPosition(wordsWithPosition, "ילדים",
            w => int.TryParse(w, out var i) && i < 20 ? i : (int?)null);

        // 4. ברוטו לפנסיה
        payslip.PensionGross = FindValueByPosition(wordsWithPosition, "לפנסיה",
            w => decimal.TryParse(w.Replace(",", ""), out var d) && d >= 100 && d < 50000 ? d : (decimal?)null);

        // 5. ותק בעבודה
        payslip.Seniority = FindValueByPosition(wordsWithPosition, "בעבודה",
            w => decimal.TryParse(w, out var d) && d < 50 ? d : (decimal?)null);

        // 6. מספר זהות
        payslip.IdNumber = FindValueByPosition(wordsWithPosition, "זהות",
            w => (w.Length == 9 && w.All(char.IsDigit)) ? w : null);

        // 7. חודש
        payslip.Month = FindValueByPosition(wordsWithPosition, "חודש",
            w => (w.Contains("/") && w.Length >= 7) ? w : null);

        // חישוב רמת ביטחון ממוצעת
        var confidenceScores = result.Pages
            .SelectMany(p => p.Words ?? [])
            .Where(w => w.Confidence > 0)
            .Select(w => (double)w.Confidence)
            .ToList();

        payslip.Confidence = confidenceScores.Any() ? confidenceScores.Average() : 0;

        _logger.LogInformation("חולצו {Count} מתוך 7 שדות חיוניים", CountExtractedFields(payslip));

        return payslip;
    }

    private decimal? FindDecimalValue(Dictionary<string, string> kvPairs, params string[] keys)
    {
        foreach (var key in keys)
        {
            var matchingKey = kvPairs.Keys.FirstOrDefault(k => 
                k.Contains(key, StringComparison.OrdinalIgnoreCase));
            
            if (matchingKey != null)
            {
                var value = kvPairs[matchingKey].Replace(",", "").Replace("₪", "").Trim();
                if (decimal.TryParse(value, out var result))
                {
                    _logger.LogDebug("נמצא {Key}: {Value}", key, result);
                    return result;
                }
            }
        }
        _logger.LogWarning("לא נמצא ערך עבור: {Keys}", string.Join(", ", keys));
        return null;
    }

    private int? FindIntValue(Dictionary<string, string> kvPairs, params string[] keys)
    {
        foreach (var key in keys)
        {
            var matchingKey = kvPairs.Keys.FirstOrDefault(k => 
                k.Contains(key, StringComparison.OrdinalIgnoreCase));
            
            if (matchingKey != null)
            {
                if (int.TryParse(kvPairs[matchingKey], out var result))
                {
                    _logger.LogDebug("נמצא {Key}: {Value}", key, result);
                    return result;
                }
            }
        }
        _logger.LogWarning("לא נמצא ערך עבור: {Keys}", string.Join(", ", keys));
        return null;
    }

    private string? FindStringValue(Dictionary<string, string> kvPairs, params string[] keys)
    {
        foreach (var key in keys)
        {
            var matchingKey = kvPairs.Keys.FirstOrDefault(k => 
                k.Contains(key, StringComparison.OrdinalIgnoreCase));
            
            if (matchingKey != null)
            {
                var value = kvPairs[matchingKey].Trim();
                if (!string.IsNullOrWhiteSpace(value))
                {
                    _logger.LogDebug("נמצא {Key}: {Value}", key, value);
                    return value;
                }
            }
        }
        _logger.LogWarning("לא נמצא ערך עבור: {Keys}", string.Join(", ", keys));
        return null;
    }

    private int CountExtractedFields(PayslipData payslip)
    {
        int count = 0;
        if (payslip.NetSalary.HasValue) count++;
        if (!string.IsNullOrEmpty(payslip.FamilyStatus)) count++;
        if (payslip.Children.HasValue) count++;
        if (payslip.PensionGross.HasValue) count++;
        if (payslip.Seniority.HasValue) count++;
        if (!string.IsNullOrEmpty(payslip.IdNumber)) count++;
        if (!string.IsNullOrEmpty(payslip.Month)) count++;
        return count;
    }

    private string? GetContentType(string fileName)
    {
        var extension = Path.GetExtension(fileName).ToLowerInvariant();
        return extension switch
        {
            ".pdf" => "application/pdf",
            ".jpg" or ".jpeg" => "image/jpeg",
            ".png" => "image/png",
            ".tiff" or ".tif" => "image/tiff",
            _ => null
        };
    }

    private string GetAllText(AnalyzeResult result)
    {
        var allLines = result.Pages
            .SelectMany(p => p.Lines ?? [])
            .Select(l => l.Content)
            .ToList();
        
        return string.Join("\n", allLines);
    }

    // פונקציות חיפוש לפי מיקום גיאוגרפי
    private T? FindValueByPosition<T>(List<WordInfo> words, string keyword, Func<string, T?> validator) where T : struct
    {
        // מצא את הכותרת
        var header = words.FirstOrDefault(w => w.Text.Contains(keyword, StringComparison.OrdinalIgnoreCase));
        if (header == null) return null;

        // מצא את המילה הקרובה ביותר שנמצאת מימין או מטה לכותרת
        var candidates = words.Where(w => 
            w.Text != header.Text && // לא אותה מילה
            (w.CenterX > header.CenterX || // מימין
             w.CenterY > header.CenterY)    // או מטה
        ).ToList();

        // מיין לפי מרחק
        var sorted = candidates
            .Select(w => new
            {
                Word = w,
                Distance = Math.Sqrt(Math.Pow(w.CenterX - header.CenterX, 2) + Math.Pow(w.CenterY - header.CenterY, 2))
            })
            .OrderBy(x => x.Distance)
            .ToList();

        // נסה את המילים הקרובות ביותר
        foreach (var item in sorted.Take(10))
        {
            var result = validator(item.Word.Text);
            if (result.HasValue)
            {
                _logger.LogInformation("נמצא {Keyword}: {Value} (מרחק: {Distance:F1})", keyword, result.Value, item.Distance);
                return result;
            }
        }

        return null;
    }

    private string? FindValueByPosition(List<WordInfo> words, string keyword, Func<string, string?> validator)
    {
        var header = words.FirstOrDefault(w => w.Text.Contains(keyword, StringComparison.OrdinalIgnoreCase));
        if (header == null) return null;

        var candidates = words.Where(w => 
            w.Text != header.Text &&
            (w.CenterX > header.CenterX || w.CenterY > header.CenterY)
        ).ToList();

        var sorted = candidates
            .Select(w => new
            {
                Word = w,
                Distance = Math.Sqrt(Math.Pow(w.CenterX - header.CenterX, 2) + Math.Pow(w.CenterY - header.CenterY, 2))
            })
            .OrderBy(x => x.Distance)
            .ToList();

        foreach (var item in sorted.Take(10))
        {
            var result = validator(item.Word.Text);
            if (result != null)
            {
                _logger.LogInformation("נמצא {Keyword}: {Value} (מרחק: {Distance:F1})", keyword, result, item.Distance);
                return result;
            }
        }

        return null;
    }

    // פונקציות חיפוש חכמות (ישנות - לא בשימוש)
    private decimal? FindNextDecimal(List<string> words, string keyword, int maxDistance = 5, decimal? max = null, decimal? min = null)
    {
        if (words.Count == 0) return null;
        
        var index = string.IsNullOrEmpty(keyword) 
            ? -1 
            : words.FindIndex(w => w.Contains(keyword, StringComparison.OrdinalIgnoreCase));
        
        var startIndex = index == -1 ? 0 : index + 1;

        for (int i = startIndex; i < Math.Min(startIndex + maxDistance, words.Count); i++)
        {
            if (decimal.TryParse(words[i].Replace(",", ""), out var value))
            {
                if ((max == null || value <= max.Value) && (min == null || value >= min.Value))
                {
                    _logger.LogInformation("נמצא {Keyword}: {Value}", keyword ?? "ערך", value);
                    return value;
                }
            }
        }
        return null;
    }

    private int? FindNextInt(List<string> words, string keyword, int max = 100)
    {
        var index = words.FindIndex(w => w.Contains(keyword, StringComparison.OrdinalIgnoreCase));
        if (index == -1) return null;

        for (int i = index + 1; i < Math.Min(index + 5, words.Count); i++)
        {
            if (int.TryParse(words[i], out var value) && value <= max)
            {
                _logger.LogInformation("נמצא {Keyword}: {Value}", keyword, value);
                return value;
            }
        }
        return null;
    }

    private string? FindNextWord(List<string> words, string keyword, Func<string, bool> validator)
    {
        var index = words.FindIndex(w => w.Contains(keyword, StringComparison.OrdinalIgnoreCase));
        if (index == -1) return null;

        for (int i = index + 1; i < Math.Min(index + 5, words.Count); i++)
        {
            if (validator(words[i]))
            {
                _logger.LogInformation("נמצא {Keyword}: {Value}", keyword, words[i]);
                return words[i];
            }
        }
        return null;
    }
}
