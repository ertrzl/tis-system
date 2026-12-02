# Tələbə İnformasiya Sistemi (TİS)

Azərbaycan universitetləri üçün çoxkurumlu (multi-tenant) tələbə məlumat sistemi. Portfel layihəsi.

- **Backend:** ASP.NET Core (net10.0) + EF Core + SQL Server
- **Frontend:** React + TypeScript (Vite)
- **Dillər:** Azərbaycan dili (əsas), İngilis və Rus dilləri
- **Testlər:** xUnit (134 test), CI-da avtomatik işləyir

## Qovluq strukturu

```
tis-system/
  Tis.slnx
  Dockerfile, docker-compose.yml, .env.example, .dockerignore, start-dev.ps1
  .github/workflows/ci.yml
  frontend/                      React (Vite)
    src/api, auth, components, pages
    src/i18n/locales/            az.json, en.json, ru.json (UI mətnləri)
  src/
    Core/
      Tis.Domain/                Common (BaseEntity), Entities, Enums
      Tis.Application/           Interfaces (Repositories, Services), DTOs, Validators, Exceptions,
                                 MappingProfiles, Common (Loc, PagedResult, SimpleCsv), Locales/*.json (API mesajları)
    Tis.Persistence/             TisDbContext, Configurations, Converters, Migrations,
                                 Implementations (Repositories/Generic, Services)
    Tis.Infrastructure/          JWT və token xidməti, CurrentUser, Email (Smtp/Console/Disabled)
    Tis.Api/                     Controllers, Middlewares, Filters, Extensions, Program.cs
  tests/
    Tis.Tests/                   xUnit testləri (yaddaşdakı SQLite ilə)
```

Asılılıq istiqaməti: `Api → Persistence, Infrastructure → Application → Domain`.

## Rollar və axın

| Rol | Nə edə bilər |
|-----|--------------|
| **SuperAdmin** | Platformanın sahibi (`PLATFORM` universiteti). Universitet yaradır (ilk admin ilə), aktiv/passiv edir, ilk adminə dəvəti yenidən göndərir |
| **Admin** | Öz universitetinin istifadəçilərini idarə edir: tələbə/müəllim/admin əlavə edir (tək-tək və CSV ilə), düzəldir, aktiv/passiv edir, dəvəti yenidən göndərir. **Akademik strukturu** qurur və tələbələri qruplara təyin edir |
| **Teacher, Student** | Daxil olurlar (qiymət, davamiyyət və s. sonrakı mərhələlərdə) |

Açıq "Qeydiyyat" səhifəsi **yoxdur**: hesabı universitet açır. İstifadəçi əlavə olunanda ona e-poçtla birdəfəlik **dəvət
bağlantısı** gedir, parolunu orada özü təyin edir (kimsə, hətta admin belə, parolu bilmir). Tələbələr **tələbə nömrəsi və
ya e-poçt** ilə, digərləri e-poçtla daxil olur; hər girişdə universitet kodu da yazılır.

## Akademik struktur

Fakültənin altında **iki ayrı qol** var (Azərbaycan universitetlərində belədir):

```
Fakültə
 ├─ Kafedralar   → müəllimlər və fənlər buraya bağlanacaq
 └─ İxtisaslar   → tələbə qrupları buraya bağlıdır
      └─ Qruplar (qəbul ili ilə)  ← tələbələr buraya təyin olunur
```

Admin hamısını **Akademik struktur** səhifəsində ağac kimi görür və idarə edir (`/api/structure`). Qaydalar: ad eyni
valideynin altında unikaldır (böyük/kiçik hərf fərq etmir), altında nəsə olan qeyd silinmir (409), tələbə yalnız bir
qrupda ola bilər və qrup yalnız tələbələrə təyin olunur. Hər universitetin strukturu tamamilə ayrıdır.

## Hazır altyapı

| Mövzu | Necə işləyir |
|-------|--------------|
| Çoxuniversitetlilik | Hər qeyd `TenantId` daşıyır. `TisDbContext` hər sorğunu avtomatik hazırkı istifadəçinin universitetinə görə süzür və yeni qeydə `TenantId` yazır. E-poçt və tələbə nömrəsi hər universitetdə ayrı-ayrı unikaldır |
| Giriş | Universitet kodu + (tələbə nömrəsi **və ya** e-poçt) + parol. JWT giriş tokeni (15 dəq) + yenilənmə tokeni (30 gün) |
| Yenilənmə tokeni | Bazada yalnız SHA-256 hash-i. Hər istifadədə yenisi ilə əvəz olunur. Köhnəsi təkrar gəlsə, istifadəçinin bütün sessiyaları ləğv olunur |
| Anlıq hesab yoxlaması | Pasif edilən istifadəçinin və ya universitetin köhnə giriş tokeni də **dərhal** rədd olunur (30 san cache, status dəyişəndə təmizlənir) |
| Hesab kilidi | Ardıcıl 5 uğursuz parol cəhdindən sonra 15 dəqiqə bağlanır (`Auth` ayarları) |
| Dəvət | Birdəfəlik hash-lənmiş token, 7 gün. Bağlantı API cavabında **yalnız Development-də** qaytarılır |
| CSV idxalı | Vergül/nöqtəli vergül, BOM, dırnaq, Azərbaycan/İngilis/Rus rol adları. Düzgün sətirlər yaranır, səhvlər sətir-sətir bildirilir (maks. 500 sətir) |
| Rate limiting | Giriş/yeniləmə/çıxış/dəvət: ünvana görə 20/dəq. Qalan sorğular: 600/dəq ("RateLimiting" ayarları) |
| Doğrulama | FluentValidation, hər DTO üçün bir doğrulayıcı. Xətalar 400 + üç dildə mesaj |
| Xəta idarəsi | `BaseException` → HTTP statusu (400/401/403/404/409/429). Gözlənilməyən xəta ümumi 500 olur |
| Loglama | Serilog: konsol + `logs/app-.log` (gündəlik, 14 gün). Hər sətirdə istifadəçi və IP |
| Təhlükəsizlik | Təhlükəsizlik başlıqları, `Server` başlığı yoxdur, CSP (Development-dən kənarda), `/api` üçün `no-store` |
| Çoxdillilik | API mesajları `Loc.T("açar")` ilə `Locales/*.json`-dan, `Accept-Language`-ə görə. Yeni dil = yeni JSON faylı |
| Verilənlər | Ümumi `IRepository<T>`, `BaseEntity` (CreatedAt/UpdatedAt avtomatik), tarixlər UTC, `PagedResult<T>`, AutoMapper |
| E-poçt | `IEmailSender`: SMTP ilə (MailKit). SMTP yoxdursa Development-də konsola yazılır, digərində atılır |
| Arxa plan | `MaintenanceBackgroundService`: köhnə yenilənmə tokenlərini təmizləyir |
| Sağlamlıq | `GET /health` (verilənlər bazası cavab verirsə 200). Swagger: `/swagger` (yalnız Development) |

Hələ yoxdur (lazım olanda əlavə olunacaq): **parol sıfırlama** ("Parolumu unutdum", e-poçt tələb edir), müəllimlərin
kafedraya təyini, fənlər, qiymətlər, davamiyyət, fayl yükləmə.

## Lokalda işə salmaq

1. SQL Server Express işləməlidir (`MSSQL$SQLEXPRESS` servisi). Bağlantı sətri `src/Tis.Api/appsettings.json` içindədir.
2. Verilənlər bazasını yaradın:

```powershell
dotnet tool restore
dotnet ef database update -p src/Tis.Persistence -s src/Tis.Api
```

3. `src/Tis.Api/appsettings.Development.json` faylını yaradın (git-ə düşmür, gizli məlumat saxlayır):

```json
{
  "Jwt": { "SecretKey": "ən-azı-32-simvolluq-təsadüfi-mətn" },
  "Seed": {
    "SuperAdminEmail": "superadmin@tis.az",
    "SuperAdminPassword": "öz-parolunuz",
    "TenantCode": "DEMO",
    "AdminEmail": "admin@demo.az",
    "AdminPassword": "öz-parolunuz",
    "DemoStudentNumber": "20240001",
    "DemoStudentEmail": "student@demo.az"
  }
}
```

   Parol təyin olunubsa tətbiq başlayanda müvafiq hesablar yaradılır: `SuperAdminPassword` → `PLATFORM` universiteti və
   SuperAdmin; `AdminPassword` → nümunə universitet (`DEMO`) və admini; `DemoStudent*` → eyni parolla test tələbəsi.

4. İşə salın: Visual Studio-da **`Tis.Api`** başlanğıc layihəsi, **`http`** profili və **Debug** konfiqurasiyası ilə yaşıl düymə
   (API ilə birlikdə Vite də açılır və brauzer saytı göstərir) və ya

```powershell
.\start-dev.ps1
```

   Sayt `http://localhost:5173`, API `http://localhost:5190`-dadır. API-nin ünvanı (`/`) Development-də saytın ünvanına
   yönləndirilir.

5. İlk universiteti yaratmaq: `PLATFORM` kodu və SuperAdmin hesabı ilə daxil olun → **Universitetlər** → yeni universitet.
   Development-də dəvət bağlantısı ekranda göstərilir (SMTP lazım deyil).

Yeni migration: `dotnet ef migrations add <Ad> -p src/Tis.Persistence -s src/Tis.Api -o Contexts/Migrations`

## Testlər

```powershell
dotnet test
```

134 test, yaddaşdakı SQLite ilə işləyir (SQL Server lazım deyil). Əhatə: universitet izolasiyası (bir universitetin
istifadəçisi başqasının məlumatını görmür), unikal indekslər, giriş/hesab kilidi/yenilənmə tokeni/dəvət axını, istifadəçi
servisi (əlavə, düzəliş, aktiv/passiv, CSV), akademik struktur (ağac, ad təkrarı, silmə qaydaları, qrup təyini), hesab
status cache-i, doğrulayıcılar, CSV oxuyucu, token xidməti. Azərbaycan dilindəki "I/ı" problemi üçün reqressiya testi də var.

## Docker ilə

`.env.example` faylını `.env` kimi kopyalayın, `SA_PASSWORD` və `JWT_SECRET_KEY` təyin edin, sonra `docker compose up --build`
və http://localhost:8080 ünvanını açın.

## 1 aylıq plan

| Həftə | Hədəf |
|-------|-------|
| 1 | **Hazırdır:** altyapı, giriş, SuperAdmin və universitetlər, istifadəçi idarəsi (əlavə, CSV, düzəliş, aktiv/passiv), dəvət |
| 2 | **Akademik struktur hazırdır** (fakültə, kafedra, ixtisas, qrup, tələbənin qrupu). Sırada: müəllim-kafedra, fənlər, semestr, dərs cədvəli |
| 3 | Davamiyyət, qiymətlər (50+50 balla, qəbul həddi ayarlana bilən), tələbə və müəllim panelləri |
| 4 | Transkript PDF, elanlar, parol sıfırlama (e-poçt), deploy, ekran görüntüləri |
