# StudentApp — ASP.NET Core MVC Capstone (1–7 апта)

**Студент:** Aidos Oralbek · **Тобы:** ИСК243
**Пән:** .NET және C# платформасында ақпараттық қосымшаларды әзірлеу

**Репозиторий:** https://github.com/oralbekaidos-sudo/StudentApp

Студенттерді есепке алу веб-қосымшасы: Identity (тіркелу, кіру, Admin/Student рөлдері), CRUD,
іздеу, пагинация, аватар жүктеу, Production баптаулары.

## Жүйелік талаптар
| Құрал | Нұсқа |
|---|---|
| .NET SDK | 10.0 (`net10.0`) — Visual Studio 2026 / `dotnet --version` ≥ 10.0 |
| EF Core / Identity | 10.0.15 |
| Дерекқор | SQLite (`studentapp.db`, файл репозиторийге түспейді) |
| EF құралы | `dotnet tool install --global dotnet-ef` |
| IIS (міндетті емес) | ASP.NET Core Hosting Bundle 10.0 |

## Іске қосу (Development)
```bash
git clone https://github.com/oralbekaidos-sudo/StudentApp.git
cd StudentApp/StudentApp
dotnet restore
```
1. **Тесттік Admin аккаунты.** `appsettings.Local.example.json` файлын `appsettings.Local.json` деп көшіріп,
   өз email/құпиясөзіңізді жазыңыз (файл `.gitignore`-да). Немесе User Secrets:
   ```bash
   dotnet user-secrets set "SeedAdmin:Email" "admin@studentapp.kz"
   dotnet user-secrets set "SeedAdmin:Password" "<күшті-құпиясөз>"
   ```
2. **Миграция.** Development-та `Database:ApplyMigrationsOnStartup = true`, сондықтан бірінші іске қосуда
   миграциялар өздігінен қолданылады. Қолмен: `dotnet ef database update`.
3. **Іске қосу:** `dotnet run` → http://localhost:5080
4. **Student аккаунты:** `/Account/Register` бетінде тіркелу (жаңа пайдаланушы әрқашан `Student` рөлін алады).

Visual Studio-да: `StudentApp.slnx` ашып, профильді таңдаңыз — `StudentApp` (Development, :5080)
немесе `StudentApp (Production)` (:5090).

## Конфигурация және құпиялар
Репозиторийде нақты құпия мән **жоқ**. Production-да мәндер environment variables арқылы беріледі:

| Кілт | Environment variable | Сипаттама |
|---|---|---|
| `ConnectionStrings:DefaultConnection` | `ConnectionStrings__DefaultConnection` | Дерекқорға қосылу жолы |
| `SeedAdmin:Email` | `SeedAdmin__Email` | Бастапқы Admin email |
| `SeedAdmin:Password` | `SeedAdmin__Password` | Бастапқы Admin құпиясөзі |
| `Database:ApplyMigrationsOnStartup` | `Database__ApplyMigrationsOnStartup` | Тек бақыланатын бірінші жариялауда `true` |

`.gitignore`: `*.db`, `appsettings.Local.json`, `secrets.json`, `.env`, `bin/`, `obj/`, `publish/`,
`wwwroot/uploads/**` (пайдаланушы жүктеген файлдар).

## Миграциялар
| Миграция | Апта | Мазмұны |
|---|---|---|
| `20261125090000_InitialIdentity` | 5 | Identity кестелері, `ApplicationUser` (FirstName, LastName), Students |
| `20261201150000_Week6_StudentProfileSearch` | 6 | FirstName, LastName, Specialty, `ProfileImagePath` (nullable), SearchIndex |
| `20261201150500_Week6_SeedStudents` | 6 | 12 тесттік студент, `IX_Students_SearchIndex` |

## Жариялау (Production)
**Жариялау алдындағы рет (миграция әр сұрауда/іске қосуда ОРЫНДАЛМАЙДЫ):**
1. Дерекқордың резервтік көшірмесі: `copy studentapp.db backup\studentapp_YYYYMMDD.db`
2. Миграциялар SQL скриптін тексеру: `dotnet ef migrations script --idempotent -o migrate.sql`
3. Миграцияны қолдану: `dotnet ef database update` (немесе `migrate.sql`)
4. Release жинағы: `dotnet publish -c Release -o ./publish`
   (`FolderProfile.pubxml`-да `DeleteExistingFiles=false` — бумадағы `studentapp.db` пен `wwwroot/uploads` өшпейді)
5. Smoke test: басты бет, кіру, тізім, іздеу, аватар.
6. **Rollback:** ескі `publish` бумасын және резервтік `.db` көшірмесін қалпына келтіру
   (немесе `dotnet ef database update <алдыңғы_миграция>`).

**IIS:** Hosting Bundle 10.0 → жаңа сайт, физикалық жол = `publish` бумасы →
Application Pool: **No Managed Code** → пул пайдаланушысына (`IIS AppPool\StudentApp`) бумаға
оқу, `wwwroot/uploads` пен `.db` бумасына жазу рұқсаты → environment variables `web.config`
немесе сервер деңгейінде беріледі. `web.config` файлын `dotnet publish` өзі жасайды (ANCM).

## Қауіпсіздік
- Құпиясөздер тек хэш түрінде; Admin деректері кодта емес.
- Барлық POST әрекеттерінде `[ValidateAntiForgeryToken]`; Logout тек POST.
- `[Authorize]` барлық `/Students` бетінде; Create/Edit/Delete — `[Authorize(Roles = "Admin")]`.
- Аватар: ≤ 2 МБ, тек `.jpg/.jpeg/.png`, Content-Type және файл сигнатурасы (magic bytes) тексеріледі,
  атауы Guid арқылы жаңадан жасалады, `/uploads` үшін `X-Content-Type-Options: nosniff`.
- Production: `UseExceptionHandler` + `UseHsts` + `UseHttpsRedirection`; Stack Trace тек журналда.
- `/Home/ThrowTest` (T09) тек `Diagnostics:EnableThrowTest = true` болғанда жұмыс істейді
  (`StudentApp (Production)` профилінде қосулы), нақты серверде — 404.
- CDN скрипттері мен стильдері SRI (`integrity`) хэшімен қосылған.

## Тестілеу
- 5-апта: [`docs/TEST_PLAN_week5.md`](docs/TEST_PLAN_week5.md)
- 6-апта: [`docs/TEST_REPORT_week6.md`](docs/TEST_REPORT_week6.md)
- 7-апта (12+ сценарий, қателер): [`docs/TEST_REPORT_week7.md`](docs/TEST_REPORT_week7.md)
- Скриншоттар: [`docs/screenshots/`](docs/screenshots/)
