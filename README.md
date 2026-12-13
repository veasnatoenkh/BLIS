# BLIS – ប្រព័ន្ធគ្រប់គ្រងសាលា (School Management System)

Website គ្រប់គ្រងសាលាពេញលេញ សរសេរដោយ **C# / ASP.NET Core 8 Blazor Server**, EF Core និង MudBlazor។
UI ពីរភាសា (ខ្មែរ / English), មាន dark mode និងប្រើបានលើទូរស័ព្ទ។

## មុខងារ (Features)

| ផ្នែក | មុខងារ |
|---|---|
| គណនី | Login, តួនាទី Admin និង Teacher, ប្ដូរពាក្យសម្ងាត់ |
| ការចុះឈ្មោះ | Form ដាក់ពាក្យសាធារណៈ (`/apply`) → Admin អនុម័ត → ក្លាយជាសិស្ស (បង្កើតអត្តលេខ ថ្នាក់ វគ្គ និងថ្លៃដោយស្វ័យប្រវត្តិ) |
| សិស្ស | ប្រវត្តិរូប រូបថត ថ្នាក់ ស្ថានភាព, នាំចូលពី Excel, នាំចេញ Excel |
| គ្រូ / មុខវិជ្ជា / ថ្នាក់ | គ្រប់គ្រងទាំងអស់ គ្រូបន្ទុកថ្នាក់ បន្ទប់ |
| វគ្គសិក្សា | ឈ្មោះ រយៈពេល តម្លៃ គ្រូ, ចុះឈ្មោះសិស្ស, បញ្ចប់វគ្គ → វិញ្ញាបនបត្រ |
| ឆ្នាំសិក្សា | ឆ្នាំសិក្សា ឆមាស, ការឡើងថ្នាក់ (រក្សាប្រវត្តិ) |
| កាលវិភាគ | តាមថ្នាក់ / គ្រូ / វគ្គ, ពិនិត្យម៉ោងជាន់គ្នា |
| វត្តមាន | ចុច វត្តមាន / អវត្តមាន / ច្បាប់ / យឺត, របាយការណ៍ និងអត្រា % |
| ពិន្ទុ | ការប្រឡង បញ្ចូលពិន្ទុ និទ្ទេស A-F, ព្រឹត្តិបត្រពិន្ទុ (បោះពុម្ព) |
| ថ្លៃសិក្សា | ថ្លៃតាមសិស្ស ឬទាំងថ្នាក់, បញ្ចុះតម្លៃ, បង់ម្ដងឬច្រើនដង, បង្កាន់ដៃបោះពុម្ព |
| ប្រាក់ខែគ្រូ | កត់ម៉ោងបង្រៀន, គណនាប្រាក់ខែ (គោល + ម៉ោង × តម្លៃ + រង្វាន់ − កាត់) |
| ចំណូល / ចំណាយ | កត់ត្រា, សង្ខេប, ក្រាហ្វ |
| ច្បាប់ឈប់ | សិស្ស/គ្រូស្នើ → Admin អនុម័ត (សិស្សមានច្បាប់ = "ច្បាប់" ក្នុងវត្តមានដោយស្វ័យប្រវត្តិ) |
| កាតសិស្ស QR | បោះពុម្ពកាតទំហំ CR80, ស្កេន QR → ទំព័របញ្ជាក់សិស្ស `/verify/{code}` |
| Dashboard | Stat cards, ក្រាហ្វវត្តមាន ចំណូល/ចំណាយ សិស្សតាមថ្នាក់ |
| របាយការណ៍ | Excel (ClosedXML), PDF តាម Print → Save as PDF |
| Google Drive | ផ្ញើ Excel ទៅ Drive (ចុចដោយដៃ ឬរាល់ថ្ងៃ/ខែ) និងផ្ញើតំណទៅ Telegram |
| Telegram | ការប្រជុំ/សេចក្ដីជូនដំណឹង, ពាក្យចុះឈ្មោះថ្មី, អវត្តមានញឹកញាប់, រំលឹកថ្លៃសិក្សា |
| សុវត្ថិភាព | Audit log (អ្នកណាកែអ្វី), បម្រុងទុក database ស្វ័យប្រវត្តិរាល់ថ្ងៃ |

## ដំឡើង និងដំណើរការលើកុំព្យូទ័រ (Run locally)

1. ដំឡើង **.NET 8 SDK**៖ https://dotnet.microsoft.com/download/dotnet/8.0
2. បើក Terminal / PowerShell ក្នុង folder `src/BLIS.Web` ហើយវាយ៖
   ```bash
   dotnet run
   ```
3. បើក browser ទៅ `http://localhost:5246` (មើលលេខ port ក្នុង Terminal)។
4. ចូលដោយ៖ **admin / Admin@123** (សូមប្ដូរពាក្យសម្ងាត់ភ្លាមៗ នៅ "គណនីរបស់ខ្ញុំ")។

ក្នុង Development mode កម្មវិធីបង្កើត **ទិន្នន័យសាកល្បង** (សិស្ស ៣៦ នាក់ គ្រូ ៤ នាក់ ...) និងគណនីគ្រូ **teacher / Teacher@123**។
ដើម្បីចាប់ផ្ដើមដោយគ្មានទិន្នន័យសាកល្បង៖ លុប `blis.db` ហើយដំណើរការជា Production៖
```bash
dotnet run --environment Production
```

## Database

* លំនាំដើម៖ **SQLite** (ឯកសារ `blis.db`) – មិនចាំបាច់ដំឡើងអ្វីទេ គ្រប់គ្រាន់សម្រាប់សិស្សរាប់ពាន់នាក់។
* ប្រើ **SQL Server**៖ កែ `appsettings.json`៖
  ```json
  "Database": { "Provider": "SqlServer" },
  "ConnectionStrings": { "SqlServer": "Server=.\\SQLEXPRESS;Database=BLIS;Trusted_Connection=True;TrustServerCertificate=True" }
  ```

## Telegram (ការជូនដំណឹង)

1. ក្នុង Telegram ស្វែងរក **@BotFather** → `/newbot` → ចម្លង **token**។
2. បន្ថែម bot ចូលក្រុមសាលា (ដាក់ជា admin)។
3. ផ្ញើសារមួយក្នុងក្រុម រួចបើក `https://api.telegram.org/bot<TOKEN>/getUpdates` ដើម្បីមើល **chat id** (ឧ. `-100123456789`)។
4. ក្នុង BLIS → **ការកំណត់ → Telegram** ដាក់ token និង chat id → "រក្សាទុក និងផ្ញើសារសាកល្បង"។

## Google Drive (នាំចេញ Excel)

1. ចូល https://console.cloud.google.com → បង្កើត project → **Enable Google Drive API**។
2. **OAuth consent screen** → External → បន្ថែម email របស់អ្នកជា Test user។
3. **Credentials → Create credentials → OAuth client ID → Web application** → បន្ថែម Redirect URI ដែលបង្ហាញក្នុងទំព័រការកំណត់ (ឧ. `http://localhost:5246/google/callback`)។
4. ក្នុង BLIS → **ការកំណត់ → Google Drive** ដាក់ Client ID និង secret → "រក្សាទុក និងភ្ជាប់ Google Drive" → Allow។
5. បើកជម្រើស "នាំចេញរាល់ថ្ងៃ" ឬ "របាយការណ៍ប្រចាំខែ" តាមតម្រូវការ។

## ការបម្រុងទុក (Backup)

* បម្រុងទុក database ស្វ័យប្រវត្តិរាល់ថ្ងៃ (ក្រោយម៉ោងដែលកំណត់ លំនាំដើម 18:00) ទៅ folder `Backups/` (រក្សា ៣០ ថ្ងៃ)។
* ចុច "បម្រុងទុកឥឡូវ" ក្នុងការកំណត់ ហើយទាញយកឯកសារបាន។
* ការនាំចេញ Excel ទៅ Google Drive ក៏ជាការបម្រុងទុកមួយទៀតដែរ។

## Deploy (ដាក់ឲ្យប្រើក្នុងសាលា)

### លើ VPS / Internet (ណែនាំ)

មើល **[deploy/GUIDE-km.md](deploy/GUIDE-km.md)** (ជាភាសាខ្មែរ ជំហានម្ដងមួយៗ)។ លើ Ubuntu VPS ថ្មី គ្រាន់តែ៖

```bash
curl -fsSL https://raw.githubusercontent.com/veasnatoenkh/BLIS/main/deploy/install.sh | bash
```

វាដំឡើង Docker, BLIS និង Caddy (HTTPS ស្វ័យប្រវត្តិ + WebSocket), Firewall, Backup រៀងរាល់យប់ និងបង្កើតពាក្យសម្ងាត់ admin ចៃដន្យ។
ទិន្នន័យ (database, រូបថត, backup) នៅក្នុង Docker volume `blis_blis-data` (`/data`)។ Update៖ `/opt/blis/deploy/update.sh`។

### ក្នុង LAN (កុំព្យូទ័រមួយនៅសាលា)

```bash
cd src/BLIS.Web
dotnet publish -c Release -o ../../publish
```
រួចដំណើរការ `publish/BLIS.Web.exe` (Windows) ឬ `dotnet BLIS.Web.dll` លើ server ឬ IIS / Linux service។
ដាក់ `--urls http://0.0.0.0:5000` ដើម្បីឲ្យកុំព្យូទ័រផ្សេងក្នុង network ចូលបាន។

## Tech

ASP.NET Core 8 Blazor Server · EF Core 8 (SQLite / SQL Server) · ASP.NET Identity · MudBlazor 8 · ClosedXML · QRCoder · Google.Apis.Drive.v3 · Telegram Bot API

## ដំឡើងជាកម្មវិធីលើ Desktop / ទូរស័ព្ទ (PWA)

ប្រព័ន្ធអាចដំឡើងជាកម្មវិធី មាន icon BIS លើ Desktop ហើយបើកក្នុងផ្ទាំងផ្ទាល់ខ្លួន។ ទិន្នន័យដូច Web ១០០% (ភ្ជាប់ server តែមួយ)។

- **កុំព្យូទ័រ (Chrome / Edge):** បើកគេហទំព័រ BLIS → ចុចប៊ូតុង «ដំឡើងកម្មវិធី / Install app» នៅជ្រុងខាងក្រោម ឬ icon ⊕ នៅរបារអាសយដ្ឋាន → Install។
- **Android (Chrome):** ⋮ → «Add to Home screen / Install app»។
- **iPhone (Safari):** ប៊ូតុង Share → «Add to Home Screen»។

ចំណាំ: ត្រូវប្រើ **https://** (server ពិត) ឬ `http://localhost` ទើបដំឡើងបាន។ ពេលដាច់អ៊ីនធឺណិត កម្មវិធីបង្ហាញទំព័រ «មិនមានអ៊ីនធឺណិត»។
