# 7-апта: Capstone — тест есебі, табылған қателер, жариялау

**Орта:** Windows 11, Visual Studio 2026 (18.x), .NET SDK 10.0.401 / runtime 10.0.12, SQLite
**Күні:** 01.12.2026 · **Development:** http://localhost:5080 · **Production профилі:** http://localhost:5090 ·
**Release жинағы:** `StudentApp.exe` → http://localhost:5000

## 1. Тест сценарийлері (міндетті T01–T10 + қосымша)

| ID | Сценарий | Бастапқы шарт | Қадамдар | Күтілетін нәтиже | Нақты нәтиже | Мәртебе | Дәлел |
|---|---|---|---|---|---|---|---|
| T01 | Дұрыс деректермен тіркелу | Кірмеген | `/Account/Register` → дұрыс деректер | Пайдаланушы құрылады | Құрылды, рөлі Student | ✅ | `week5/03-register-success.png` |
| T02 | Қате құпиясөзбен кіру | Аккаунт бар | Қате құпиясөз | Кіруге тыйым | «Email немесе құпиясөз қате.» | ✅ | `week5/05-login-wrong-password.png` |
| T03 | Student → Admin әрекеті | Student кірген | `/Students/Delete/1` | Қолжетімділік жоқ | AccessDenied (403 беті) | ✅ | `week5/07-student-access-denied.png` |
| T04 | Студентті қосу және өзгерту | Admin кірген | Create → Edit (мамандық, курс 3→4) | Өзгеріс сақталады | Details беті жаңа мәндерді көрсетті; іздеуде де жаңарды | ✅ | `week6/07-valid-avatar.png`, `week7/T04-edit-saved.png` |
| T05 | Аты және мамандығы бойынша іздеу | Student кірген | `ДАМИР`, `ақпараттық` | Сәйкес жазбалар | 1 және 6 жазба | ✅ | `week6/01…`, `week6/02…` |
| T06 | Іздеу шартымен бет ауыстыру | 6 нәтиже | «Келесі ›» | Сүзгі сақталады | `?pageNumber=2&searchString=ақпараттық` | ✅ | `week6/06-search-kept-page2.png` |
| T07 | JPEG/PNG жүктеу | Admin | PNG 68 КБ | Сурет профильде | Guid атауымен сақталды, көрсетілді | ✅ | `week6/07-valid-avatar.png` |
| T08 | Рұқсат етілмеген файл | Admin | `virus.html` | Қабылданбайды | Қате хабарлама, жазба сақталмады | ✅ | `week6/09-wrong-extension.png` |
| T09 | Production-да қате туғызу | Production профилі, Admin | `/Home/ThrowTest` | Stack Trace көрсетілмейді | HTTP 500, қысқа хабарлама + сұраныс нөмірі; Stack Trace тек журналда | ✅ | `week7/T09-production-error-page.png`, `week7/T09-stacktrace-in-log.png` |
| T10 | Release жинағын таза ортада іске қосу | Бос `publish` бумасы | Publish → `StudentApp.exe` | Негізгі бет пен дерекқор ашылады | Жаңа `studentapp.db` құрылды, 12 жазба, Admin кірді, іздеу жұмыс істеді | ✅ | `week7/T10-*.png` |
| T11 | 2 МБ-тан үлкен файл | Admin | 3 МБ PNG | Қабылданбайды | «Файл өлшемі 2 МБ-тан аспауы керек (3,0 МБ)» | ✅ | `week6/10-size-limit.png` |
| T12 | Жалған PNG (сигнатура) | Admin | мәтін → `photo.png` | Қабылданбайды | «Файл нақты JPEG немесе PNG суреті емес.» | ✅ | `week6/11-fake-signature.png` |
| T13 | Тіркелу валидациясы | Кірмеген | Бос форма / сәйкес емес құпиясөз | Қате хабарламалары | Барлық өрісте хабарлама | ✅ | `week5/01…`, `week5/02…` |
| T14 | Пагинация шектері | Student | `pageNumber=-5, 0, 99` | 1-бет / соңғы бет | -5, 0 → 1; 99 → 3; 12 жазба қайталанусыз | ✅ | JS fetch тексерісі |
| T15 | Logout тек POST | Кірген | `GET /Account/Logout` | Рұқсат жоқ | 405 Method Not Allowed; навбар POST формасы жұмыс істейді | ✅ | `week5/10-after-logout.png` |
| T16 | Кірмеген пайдаланушы | — | `/Students` | Login-ге бағыттау | `/Account/Login?ReturnUrl=%2FStudents` | ✅ | `week5/06-unauthorized-redirect.png` |

**Нәтиже:** 16/16 сценарий өтті (екі ақау түзетілгеннен кейін).

## 2. Табылған және түзетілген қателер

### Қате №1 — 6-апта миграциясы SQLite-та құлады
- **Белгісі:** бірінші іске қосуда `SqliteException: SQLite Error 19: 'NOT NULL constraint failed: Students.FullName'`
  (`week7/bug1-migration-sqlite-rebuild.png`).
- **Қалай табылды:** Visual Studio Debugger ерекшелікте `IdentitySeeder.SeedAsync` (MigrateAsync) жолында тоқтады;
  «Вывод → Отладка» терезесінде EF Core SQL журналы `INSERT INTO "Students"` командасында қате көрсетті.
- **Себебі:** SQLite `DROP COLUMN` операциясын тікелей орындай алмайды, EF Core кестені қайта құрады (table rebuild),
  бірақ бұл қайта құру миграцияның **соңында** орындалады. Сондықтан сол миграциядағы `InsertData` әлі жойылмаған
  `FullName NOT NULL` бағанына тап болды.
- **Шешімі:** миграция екіге бөлінді — `Week6_StudentProfileSearch` (схема) және `Week6_SeedStudents` (деректер).
  Транзакция кері қайтарылғандықтан дерекқор бүлінбеді; қайта іске қосқанда екі миграция да сәтті қолданылды.

### Қате №2 — email қайталанғанда хабарлама екі рет шығады
- **Белгісі:** «Бұл email бұрын тіркелген.» хабарламасы validation summary-де екі рет
  (`week7/bug2-duplicate-message-before.png`).
- **Қалай табылды:** T13 қолмен тестілеуде; журналда (`ILogger`) екі жазба: `DuplicateUserName` және `DuplicateEmail`.
- **Себебі:** `UserName = Email` болғандықтан Identity бір email үшін екі қате кодын қайтарады, ал контроллер
  әрқайсысын бірдей мәтінге айналдырып, ModelState-ке екі рет қосты.
- **Шешімі:** `AccountController.Register` ішінде `HashSet<string>` арқылы бірдей хабарламалар бір рет қосылады;
  техникалық кодтар бұрынғыдай журналға жазылады (`week7/bug2-duplicate-message-after.png`).

### Байқалған ескерту (түзетілді)
- Құрастыру `NU1903/NU1902` ескертулерін береді: транзитивті `SQLitePCLRaw.lib.e_sqlite3 2.1.11` және
  `System.Security.Cryptography.Pkcs 9.0.0` пакеттерінде белгілі осалдық бар. Шешім: EF Core-дың келесі патч
  нұсқасына жаңарту немесе осы пакеттерді түзетілген нұсқамен тікелей `PackageReference` арқылы көрсету.
- **Түзетілді:** EF Core / Identity пакеттері `10.0.0` → `10.0.15` жаңартылды, `dotnet list package --vulnerable` таза.

## 3. Production баптаулары
- `Development`: `UseDeveloperExceptionPage`, миграция іске қосылғанда (`Database:ApplyMigrationsOnStartup = true`).
- `Production`: `UseExceptionHandler("/Home/Error")` + `UseHsts()` + `UseHttpsRedirection()`; қате беті тек
  сұраныс нөмірін көрсетеді, `HomeController.Error` толық ерекшелікті `ILogger.LogError` арқылы жазады.
- Миграция Production-да әдепкі бойынша **өшірулі**; қолданылмаған миграция болса, қосымша `LogCritical` жазып,
  seed-ті орындамайды.
- `appsettings.Local.json` (құпиялар) publish нәтижесіне көшірілмейді (`CopyToPublishDirectory="Never"`).

## 4. Жариялау дәлелі
- Visual Studio → «Опубликовать» → Folder профилі, Release: «Публикация выполнена 01.12.2026 в 21:21»
  (`week7/T10-publish-success.png`). CLI баламасы: `dotnet publish -c Release -o ./publish`.
- `publish` бумасында `web.config` (ANCM, IIS үшін) бар; `appsettings.Local.json` жоқ.
- Таза ортада іске қосу: бос бума + сервер конфигурациясы (`SeedAdmin`, бір реттік миграция рұқсаты) →
  `StudentApp.exe` (Production, :5000) → smoke test өтті (`week7/T10-release-smoke.png`).
