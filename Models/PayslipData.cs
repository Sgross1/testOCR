namespace PayslipAnalyzer.Models;

/// <summary>
/// 7 השדות החיוניים מתלוש השכר
/// </summary>
public class PayslipData
{
    /// <summary>
    /// שכר נטו - השכר לאחר כל הניכויים
    /// </summary>
    public decimal? NetSalary { get; set; }

    /// <summary>
    /// מצב משפחתי - נשוי/רווק/אלמן וכו'
    /// </summary>
    public string? FamilyStatus { get; set; }

    /// <summary>
    /// מספר ילדים
    /// </summary>
    public int? Children { get; set; }

    /// <summary>
    /// ברוטו לפנסיה - הסכום ממנו מחושבת הפנסיה
    /// </summary>
    public decimal? PensionGross { get; set; }

    /// <summary>
    /// ותק בעבודה (שנים)
    /// </summary>
    public decimal? Seniority { get; set; }

    /// <summary>
    /// מספר תעודת זהות
    /// </summary>
    public string? IdNumber { get; set; }

    /// <summary>
    /// חודש התלוש (לדוגמה: 09/2024)
    /// </summary>
    public string? Month { get; set; }

    /// <summary>
    /// רמת הביטחון בזיהוי (0-1)
    /// </summary>
    public double Confidence { get; set; }

    /// <summary>
    /// שדות נוספים שזוהו אבל לא חיוניים
    /// </summary>
    public Dictionary<string, string> AdditionalFields { get; set; } = new();
}
