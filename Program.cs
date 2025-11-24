using PayslipAnalyzer.Services;
using Microsoft.AspNetCore.Http.Features;

var builder = WebApplication.CreateBuilder(args);

// הגדרות להעלאת קבצים גדולים (עד 10MB)
builder.Services.Configure<FormOptions>(options =>
{
    options.MultipartBodyLengthLimit = 10 * 1024 * 1024; // 10MB
});

// רישום שירותים
builder.Services.AddSingleton<DocumentService>();
builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
    {
        policy.AllowAnyOrigin().AllowAnyMethod().AllowAnyHeader();
    });
});

var app = builder.Build();

app.UseCors();
app.UseDefaultFiles();
app.UseStaticFiles();

// API Endpoint להעלאת תלושים (ללא antiforgery)
app.MapPost("/api/analyze", async (IFormFile file, DocumentService docService) =>
{
    if (file == null || file.Length == 0)
        return Results.BadRequest(new { error = "לא הועלה קובץ" });

    // בדיקת סוג קובץ
    var allowedExtensions = new[] { ".pdf", ".jpg", ".jpeg", ".png", ".tiff" };
    var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
    
    if (!allowedExtensions.Contains(extension))
        return Results.BadRequest(new { error = "סוג קובץ לא נתמך. יש להעלות PDF או תמונה" });

    try
    {
        using var stream = file.OpenReadStream();
        var result = await docService.AnalyzePayslipAsync(stream, file.FileName);
        
        return Results.Ok(new
        {
            success = true,
            data = result,
            message = "הניתוח הושלם בהצלחה"
        });
    }
    catch (Exception ex)
    {
        return Results.Problem(
            detail: ex.Message,
            title: "שגיאה בניתוח התלוש"
        );
    }
}).DisableAntiforgery();

// בדיקת תקינות
app.MapGet("/api/health", () => Results.Ok(new { status = "healthy", service = "Payslip Analyzer" }));

app.Run();
