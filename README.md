# מנתח תלושי שכר - Azure Document Intelligence

מערכת לניתוח תלושי שכר ישראליים באמצעות Azure Document Intelligence.

## 🎯 תכונות

- ✅ זיהוי אוטומטי של 7 שדות חיוניים:
  - 💰 שכר נטו
  - 👨‍👩‍👧‍👦 מצב משפחתי
  - 👶 מספר ילדים
  - 🏦 ברוטו לפנסיה
  - ⏱️ ותק בעבודה
  - 🆔 מספר זהות
  - 📅 חודש התלוש

- 📄 תמיכה בפורמטים: PDF, JPG, PNG, TIFF
- 🎨 ממשק משתמש עברי ידידותי
- 🚀 ניתוח מהיר בענן Azure

## 📋 דרישות מקדימות

- .NET 8.0 SDK
- חשבון Azure עם Document Intelligence
- Visual Studio Code או Visual Studio

## ⚙️ התקנה והגדרה

### 1. התקנת תלויות

```bash
dotnet restore
```

### 2. הגדרת Azure Credentials

ערוך את הקובץ `appsettings.json` והכנס את הפרטים שלך:

```json
{
  "Azure": {
    "DocumentIntelligence": {
      "Key": "YOUR_AZURE_KEY_HERE",
      "Endpoint": "https://YOUR_ENDPOINT.cognitiveservices.azure.com/"
    }
  }
}
```

**⚠️ אל תשתף את ה-Key שלך בגיט!**

### 3. הרצה

```bash
dotnet run
```

הדפדפן ייפתח אוטומטית בכתובת: `http://localhost:5000`

## 📖 שימוש

1. פתח את הדפדפן בכתובת המוצגת
2. גרור תלוש שכר או לחץ לבחירת קובץ
3. לחץ על "נתח תלוש"
4. המתן לתוצאות (כ-2-5 שניות)
5. צפה ב-7 השדות החיוניים שזוהו

## 🏗️ מבנה הפרויקט

```
PayslipAnalyzer/
├── Models/
│   └── PayslipData.cs          # מודל הנתונים
├── Services/
│   └── DocumentService.cs      # שירות Azure
├── wwwroot/
│   └── index.html              # ממשק משתמש
├── Program.cs                  # נקודת כניסה
├── appsettings.json            # הגדרות
└── PayslipAnalyzer.csproj      # פרויקט
```

## 🔧 API Endpoints

- `POST /api/analyze` - העלאת וניתוח תלוש
- `GET /api/health` - בדיקת תקינות

## 📝 רישיון

MIT License - שימוש חופשי!
