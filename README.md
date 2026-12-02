# StudentApp — университетке арналған оқу процесін басқару жүйесі

**Студент:** Aidos Oralbek · **Тобы:** ИСК243
**Пән:** .NET және C# платформасында ақпараттық қосымшаларды әзірлеу

**Репозиторий:** https://github.com/oralbekaidos-sudo/StudentApp

ASP.NET Core MVC (.NET 10) қосымшасы. 1–7 апталарда студенттерді есепке алу жүйесі жасалды (Identity, CRUD,
іздеу, пагинация, аватар, Production). 8-аптада ол университет жүйесіне кеңейтілді: факультет/мамандық/топ құрылымы,
оқытушылар, электрондық журнал, қатысу, сабақ кестесі, хабарландырулар, Excel, 2FA, REST API, үш тіл, PostgreSQL, Docker.

## Мүмкіндіктер (рөл бойынша)
| Рөл | Не істей алады |
|---|---|
| **Admin** (деканат) | Факультет → мамандық → топ құрылымы; студенттер (сүзгі, сұрыптау, мұрағат, Excel/CSV импорт-экспорт); оқытушылар және аккаунтқа шақыру; пәндер және пән тағайындау (пән + топ + оқытушы + семестр); сабақ кестесі (аудитория/оқытушы/топ қақтығысын тексереді); барлық журнал; хабарландырулар (қаласа email арқылы да); dashboard (GPA, қатысу, қарызы бар студенттер — жолақты басса, сүзілген тізім ашылады); өзгерістер журналы (audit log); «жаңа оқу жылы: курс +1» |
| **Teacher** | Тек өз пәндерінің журналы (РК1, РК2, емтихан → әріптік баға, GPA); Excel, PDF және басып шығаруға арналған ведомость; қатысу белгілеу және есеп (жіберу пайызы); өз кестесі; өз топтарына хабарландыру |
| **Student** | «Менің бетім»: бағалар, GPA, қатысу пайызы, бүгінгі сабақтар, хабарландырулар; топ кестесі; студенттер тізімі (бағаларсыз) |

**Баға есептеу (Қазақстан кредиттік жүйесі):** жіберу рейтингі ЖР = (РК1 + РК2) / 2; қорытынды = ЖР × 0.6 + Емтихан × 0.4.
ЖР < 50 → емтиханға жіберілмейді; емтихан < 50 → F. Әріптік шкала A (95–100, 4.0) … D (50–54, 1.0), F (0–49).
GPA — кредитпен өлшенген орташа. Логика: `Services/GradeCalculator.cs` (unit-тесттермен жабылған).

**Аккаунт байланысы:** тіркелген пайдаланушы студент/оқытушы жазбасына **тек email расталғаннан кейін** байланысады
(басқаның email-ымен тіркеліп, бағаларын көруге болмайды). Admin аккаунтты өзі ашып, «құпиясөз орнату» сілтемесін жібере алады.

## Жүйелік талаптар
| Құрал | Нұсқа |
|---|---|
| .NET SDK | 10.0 (`net10.0`) — Visual Studio 2026 / `dotnet --version` ≥ 10.0 |
| EF Core / Identity | 10.0.15 |
| Дерекқор | SQLite (әдепкі, `studentapp.db`) немесе PostgreSQL 17 |
| EF құралы | репозиторийде жергілікті құрал: `dotnet tool restore` → `dotnet ef ...` |
| Docker (міндетті емес) | Docker Desktop / Docker Engine + Compose |

## Іске қосу (Development)
```bash
git clone https://github.com/oralbekaidos-sudo/StudentApp.git
cd StudentApp
dotnet tool restore
cd StudentApp
dotnet restore
```
1. **Құпия баптаулар.** `appsettings.Local.example.json` → `appsettings.Local.json` деп көшіріп, мәндерді жазыңыз
   (файл `.gitignore`-да). Немесе User Secrets:
   ```bash
   dotnet user-secrets set "SeedAdmin:Email" "admin@studentapp.kz"
   dotnet user-secrets set "SeedAdmin:Password" "<күшті-құпиясөз>"
   dotnet user-secrets set "SeedDemo:TeacherPassword" "<демо-оқытушы>"   # міндетті емес
   dotnet user-secrets set "SeedDemo:StudentPassword" "<демо-студент>"   # міндетті емес
   ```
2. **Миграция және демо деректер.** Development-та `Database:ApplyMigrationsOnStartup = true` және
   `Database:SeedDemoData = true`: бірінші іске қосуда миграциялар қолданылады, 3 оқытушы, 6 пән, кесте, бағалар,
   қатысу және хабарландырулар қосылады (бір рет қана).
3. **Іске қосу:** `dotnet run` → http://localhost:5080
4. **Демо аккаунттар** (`SeedDemo` құпиясөздері берілсе): `teacher@studentapp.kz` (Teacher),
   `student@studentapp.kz` (Student, 1-студентке байланысқан). Admin — `SeedAdmin` мәндері.
5. **Хаттар.** SMTP бапталмаса, растау/қалпына келтіру хаттары `App_Data/mail-outbox/*.html` файлдарына жазылады —
   сілтемені сол жерден ашыңыз.

Visual Studio-да: `StudentApp.slnx` ашып, профильді таңдаңыз — `StudentApp` (Development, :5080)
немесе `StudentApp (Production)` (:5090).

## Конфигурация және құпиялар
Репозиторийде нақты құпия мән **жоқ**. Production-да мәндер environment variables арқылы беріледі:

| Кілт | Environment variable | Сипаттама |
|---|---|---|
| `Database:Provider` | `Database__Provider` | `Sqlite` (әдепкі) немесе `PostgreSql` |
| `ConnectionStrings:DefaultConnection` | `ConnectionStrings__DefaultConnection` | SQLite жолы |
| `ConnectionStrings:Postgres` | `ConnectionStrings__Postgres` | PostgreSQL қосылу жолы |
| `Database:ApplyMigrationsOnStartup` | `Database__ApplyMigrationsOnStartup` | Тек бақыланатын бірінші жариялауда `true` |
| `Database:SeedDemoData` | `Database__SeedDemoData` | Демо деректер (Production-да `false`) |
| `SeedAdmin:Email` / `Password` | `SeedAdmin__Email` / `SeedAdmin__Password` | Бастапқы Admin |
| `Email:Smtp:Host`, `Port`, `User`, `Password`, `From`, `EnableSsl` | `Email__Smtp__Host` т.б. | SMTP (бос болса — файлға) |
| `Identity:RequireConfirmedEmail` | `Identity__RequireConfirmedEmail` | `true` — email расталмай кіруге болмайды |
| `DataProtection:KeysPath` | `DataProtection__KeysPath` | Cookie/токен кілттерін сақтайтын бума (Docker-де `/keys`) |
| `Https:Redirect` | `Https__Redirect` | Reverse proxy артында `false` |
| `RateLimiting:AuthPermitLimit` | `RateLimiting__AuthPermitLimit` | Бір IP-ден минутына кіру әрекеті (әдепкі 10) |

`.gitignore`: `*.db`, `appsettings.Local.json`, `secrets.json`, `.env`, `bin/`, `obj/`, `publish/`, `App_Data/`,
`backup/`, `wwwroot/uploads/**`.

## Тілдер
Қазақша (әдепкі), орысша, ағылшынша — навбардағы 🌐 мәзірі (таңдау cookie-де сақталады; API үшін `?culture=ru-RU`).
**Барлық интерфейс аударылған** (~500 мәтін): беттер, формалардың атаулары мен валидация хабарламалары
(`[Display]`, `[Required]` — DataAnnotations localization), контроллер хабарламалары, кесте қақтығыстары, импорт қателері,
Excel/PDF ведомость, email хаттары, API қате мәтіндері.
Аудармалар: `Resources/SharedResource.ru.resx`, `SharedResource.en.resx` (кілт — қазақша мәтін).
Жаңа мәтін қосқанда: көріністе `@L["..."]`, контроллерде `T["..."]`, содан кейін екі resx-ке аудармасын қосыңыз.
Деректер (аты-жөні, пән, топ атаулары) аударылмайды.

## Миграциялар
| Миграция | Апта | Мазмұны |
|---|---|---|
| `20261125090000_InitialIdentity` | 5 | Identity кестелері, `ApplicationUser` (FirstName, LastName), Students |
| `20261201150000_Week6_StudentProfileSearch` | 6 | FirstName, LastName, Specialty, `ProfileImagePath`, SearchIndex |
| `20261201150500_Week6_SeedStudents` | 6 | 12 тесттік студент, `IX_Students_SearchIndex` |
| `20261202054537_Week8_UniversityStructure` | 8 | Faculties, Specialties, Groups, Teachers, Subjects, TeachingAssignments, Grades, Attendance, ScheduleEntries, Announcements, AuditLogs; Students → GroupId, Email, UserId, мұрағат өрістері |

**Week8 деректерді сақтайды:** студенттердің бұрынғы `Group`/`Specialty`/`Course` мәндері жаңа кестелерге көшіріледі
(seed-те жоқ топтар/мамандықтар автоматты құрылады). `Down` қолмен жазылған (SQLite кестені қайта құруы транзакция
соңында орындалатындықтан). Up → Down → Up нақты дерекқордың көшірмесінде тексерілді.
Ескерту: SQLite үшін EF «`PRAGMA foreign_keys = 0` транзакцияда орындалмайды» деген ескерту береді — бұл кестені
қайта құрудың қалыпты хабарламасы.

PostgreSQL миграциялары бөлек: `Migrations/Postgres` (`PostgresAppDbContext`).
```bash
dotnet ef migrations add <Атауы> --context StudentApp.Data.AppDbContext                                  # SQLite
dotnet ef migrations add <Атауы> --context StudentApp.Data.PostgresAppDbContext -o Migrations/Postgres   # PostgreSQL
```
Модель өзгергенде **екеуін де** жасау керек.

## Docker (қосымша + PostgreSQL)
```bash
cp .env.example .env      # құпиясөздерді өзгертіңіз
docker compose up -d --build
# http://localhost:8080
```
Томдар: `pgdata` (дерекқор), `uploads` (аватарлар), `dpkeys` (Data Protection кілттері), `mail` (dev хаттар).
Бірінші іске қосудан кейін `.env`-те `APPLY_MIGRATIONS=false` қойыңыз. HTTPS-ті алдындағы reverse proxy береді.

## PDF ведомость
Журнал бетіндегі «⭳ PDF ведомость» батырмасы қол қоюға дайын A4 PDF жасайды ([QuestPDF](https://www.questpdf.com)).
Қаріп: Windows-та Arial, Linux/Docker-де DejaVu Sans (Dockerfile `fonts-dejavu-core` орнатады).
**Лицензия:** QuestPDF Community — жеке тұлғалар, коммерциялық емес ұйымдар (мемлекеттік университеттер) және жылдық
табысы $1M-нан аз ұйымдар үшін тегін. Басқа жағдайда QuestPDF лицензиясын алу керек.

## REST API (мобильді қосымша үшін)
Bearer токен (1 сағ.) + refresh токен (14 күн). Development-та OpenAPI құжаты: `/openapi/v1.json`.
| Әдіс | Жол | Рұқсат |
|---|---|---|
| POST | `/api/v1/auth/token` — `{ email, password, twoFactorCode?, recoveryCode? }` | анонимді (rate limit) |
| POST | `/api/v1/auth/refresh` — `{ refreshToken }` | анонимді |
| GET | `/api/v1/me`, `/me/grades`, `/me/schedule`, `/me/announcements` | кез келген кірген |
| GET | `/api/v1/students?search=&groupId=&page=&pageSize=`, `/students/{id}` | Admin, Teacher |
| GET | `/api/v1/groups`, `/groups/{id}/schedule` | кез келген кірген |

```bash
curl -X POST http://localhost:5080/api/v1/auth/token -H "Content-Type: application/json" \
     -d '{"email":"student@studentapp.kz","password":"..."}'
curl http://localhost:5080/api/v1/me/grades -H "Authorization: Bearer <accessToken>"
```

## Жариялау (Production, IIS)
**Жариялау алдындағы рет (миграция әр сұрауда/іске қосуда ОРЫНДАЛМАЙДЫ):**
1. Дерекқордың резервтік көшірмесі: `copy studentapp.db backup\studentapp_YYYYMMDD.db`
2. Миграциялар SQL скриптін тексеру: `dotnet ef migrations script --idempotent --context StudentApp.Data.AppDbContext -o migrate.sql`
3. Миграцияны қолдану: `dotnet ef database update --context StudentApp.Data.AppDbContext` (немесе `migrate.sql`)
4. Release жинағы: `dotnet publish -c Release -o ./publish`
   (`FolderProfile.pubxml`-да `DeleteExistingFiles=false` — бумадағы `studentapp.db` пен `wwwroot/uploads` өшпейді)
5. Smoke test: басты бет, кіру (үш рөл), тізім, іздеу, журнал, кесте.
6. **Rollback:** ескі `publish` бумасын және резервтік `.db` көшірмесін қалпына келтіру
   (немесе `dotnet ef database update Week6_SeedStudents --context StudentApp.Data.AppDbContext`).

**IIS:** Hosting Bundle 10.0 → жаңа сайт, физикалық жол = `publish` бумасы → Application Pool: **No Managed Code** →
пул пайдаланушысына бумаға оқу, `wwwroot/uploads`, `App_Data` және `.db` бумасына жазу рұқсаты →
environment variables `web.config` немесе сервер деңгейінде беріледі.

## Қауіпсіздік
- Құпиясөздер тек хэш түрінде; Admin деректері кодта емес. Екі факторлы аутентификация (TOTP, QR, қалпына келтіру кодтары).
- Кіру, тіркелу, құпиясөзді қалпына келтіру және API токені: бір IP-ден минутына 10 сұраныс (rate limiting), 5 қате → бұғаттау.
- «Құпиясөзді ұмыттым» жауабы email бар-жоғын ашпайды (user enumeration қорғанысы).
- Барлық POST әрекеттерінде `[ValidateAntiForgeryToken]`; Logout тек POST. Әр контроллерде рөлдік `[Authorize]`;
  оқытушы тек өз пәндерінің журналына қол жеткізеді (серверде тексеріледі).
- Бағалар құпия: студент тек өз бағаларын көреді.
- Барлық маңызды өзгерістер (баға, студент, қатысу, кесте т.б.) `AuditLogs` кестесіне жазылады: кім, қашан, ескі → жаңа мән.
- Аватар: ≤ 2 МБ, `.jpg/.jpeg/.png`, Content-Type және сигнатура (magic bytes), Guid атауы, `nosniff`.
- CDN скрипттері мен стильдері SRI (`integrity`) хэшімен қосылған.
- Production: `UseExceptionHandler` + `UseHsts` + `UseHttpsRedirection`; Stack Trace тек журналда.
- `/Home/ThrowTest` (T09) тек `Diagnostics:EnableThrowTest = true` болғанда жұмыс істейді, нақты серверде — 404.

## Тестілеу
```bash
dotnet test        # репозиторий түбірінен: 48 тест (unit + integration)
```
- **Unit:** баға/GPA есептеу және шекаралары, кесте қақтығысы, оқу жылы/семестр, CSV/XLSX импорт парсері
  (тырнақша, BOM, Windows-1251), аватар валидациясы.
- **Integration** (`WebApplicationFactory`, уақытша SQLite): миграция + seed, рөлдік рұқсаттар, оқытушы бөтен журналды
  аша алмайды, API токен/refresh/рөлдер, баға өзгерісі audit log-қа түседі, antiforgery-сіз POST қабылданбайды.
- **2FA:** нақты TOTP кодымен (RFC 6238) браузер арқылы да, API арқылы да кіру; кодсыз/қате кодпен кіруге болмайды.
- **Email:** `SmtpEmailSender` жадтағы жалған SMTP серверге нақты SMTP протоколымен хат жібереді (жеке және 50-ден BCC топтамалар).
- **PDF** ведомость (қазақ әріптерімен) және **аударма** (kk/ru/en беттері, валидация хабарламалары).
- Қолмен тестілеу есептері: [`docs/TEST_PLAN_week5.md`](docs/TEST_PLAN_week5.md),
  [`docs/TEST_REPORT_week6.md`](docs/TEST_REPORT_week6.md), [`docs/TEST_REPORT_week7.md`](docs/TEST_REPORT_week7.md).
- Скриншоттар: [`docs/screenshots/`](docs/screenshots/)
