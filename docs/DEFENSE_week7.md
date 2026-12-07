# 7-апта: қорғауға дайындық

**Жоба:** StudentApp (ASP.NET Core MVC, .NET 10) · **Репозиторий:** https://github.com/oralbekaidos-sudo/StudentApp
**Соңғы commit:** `0ba33e3` (тапсырар алдында `git rev-parse --short HEAD` арқылы жаңартыңыз)
**Презентация:** [`docs/StudentApp_week7_presentation.pptx`](StudentApp_week7_presentation.pptx)

## 1. Тапсыру құрамы: тексеру тізімі

| Талап | Қайда |
|---|---|
| GitHub сілтемесі + соңғы commit | жоғарыда |
| README: талаптар, іске қосу, конфигурация, миграция, тест аккаунттары | [`README.md`](../README.md) |
| Тест есебі (кемінде 12 сценарий) | [`TEST_REPORT_week7.md`](TEST_REPORT_week7.md): 16 сценарий, 16/16 өтті |
| Түзетілген кемінде 2 қате | `TEST_REPORT_week7.md` → 2-бөлім (миграция SQLite-та, email хабарламасы екі рет) |
| Publish дәлелі | `screenshots/week7/T10-publish-success.png`, `T10-publish-folder.png`, `T10-release-smoke.png` |
| Production баптауы | `Program.cs`: Development-та DeveloperExceptionPage; Production-да ExceptionHandler + HSTS + HTTPS redirection |
| Құпиялар репозиторийде жоқ | `.gitignore`, `appsettings.Local.example.json`; Git тарихы тексерілді, құпия жоқ |
| 5–7 минуттық демонстрация + 5–7 слайд | төменде + `.pptx` |

## 2. Демонстрация жоспары (6 минут)

| Уақыт | Не көрсету | Не айту |
|---|---|---|
| 0:00–0:45 | Басты бет, README | Жобаның мақсаты, технологиялар (.NET 10, EF Core, Identity, SQLite/PostgreSQL) |
| 0:45–1:45 | Тіркелу → кіру (қате құпиясөз → дұрыс) | Identity, құпиясөз хэші, 5 қате → бұғаттау, rate limiting |
| 1:45–2:30 | Student ретінде `/Students/Delete/1` | Рөлдік `[Authorize]`: AccessDenied (T03) |
| 2:30–3:30 | Admin: студент қосу/өзгерту, іздеу, келесі бет | CRUD, іздеу шарты бет ауыстырғанда сақталады (T04–T06) |
| 3:30–4:15 | Аватар: PNG → OK; `.html` және жалған PNG → бас тартады | Кеңейтім + өлшем + magic bytes тексерісі, Guid атауы |
| 4:15–5:15 | Production профилі → `/Home/ThrowTest` → қысқа қате беті; журналда Stack Trace | Development пен Production айырмасы (T09) |
| 5:15–6:00 | `publish` бумасы, `web.config`, IIS қадамдары | Резервтік көшірме → миграция → publish → smoke test → rollback |

**Демо алдында:** `dotnet run` (Development, :5080) және «StudentApp (Production)» профилін (:5090) алдын ала тексеріңіз; Admin/Student аккаунттары дайын болсын.

## 3. Бақылау тестінің жауаптары

| № | Жауап | Неге |
|---|---|---|
| 1 | Ә | `dotnet publish -c Release`: Release жинағын жариялауға дайындайды |
| 2 | Ә | ExceptionHandler пайдаланушыға қысқа бет көрсетеді, толық мәлімет `ILogger` журналына жазылады |
| 3 | А | ASP.NET Core Module (ANCM): IIS пен Kestrel процесін байланыстырады |
| 4 | Ә | Breakpoint код орындалуын сол жолда тоқтатады |
| 5 | Ә | Git-тегі `appsettings.json` ішінде құпия сақталмайды, себебі тарихта мәңгі қалады |
| 6 | А | No Managed Code: ASP.NET Core өз процесінде жұмыс істейді, CLR қажет емес |
| 7 | А | Резервтік көшірме және миграция жоспары |
| 8 | А | `ILogger<T>` |
| 9 | Ә | Таза ортада smoke test сценарийлерін орындау |
| 10 | Ә | Rollback жоспары |

## 4. Рефлексия сұрақтарына жауаптар

**1. Неліктен Debug режимінде жұмыс істейтін жоба Production-ға дайын деп есептелмейді?**
Debug режимінде DeveloperExceptionPage қосулы, ол Stack Trace, SQL және файл жолдарын көрсетеді, яғни шабуылдаушыға ақпарат береді. Код оңтайландырылмаған, құпиялар `appsettings.Local.json` немесе User Secrets-тен алынады, ал серверде олар болмайды. Миграция іске қосылғанда автоматты орындалады, HTTPS/HSTS тексерілмейді. Біздің жобада T10 тесті мұны көрсетті: Release жинағын бос бумада іске қосқанда ғана сервер конфигурациясы (environment variables, бір реттік миграция рұқсаты) қажет екені белгілі болды.

**2. Миграцияны қолданба іске қосылған әр сәтте автоматты орындаудың қандай қаупі бар?**
- Резервтік көшірмесіз схема өзгереді. Миграция сәтсіз болса, деректер жоғалуы немесе дерекқор жартылай өзгерген күйде қалуы мүмкін.
- Бірнеше сервер (немесе IIS пулы қайта іске қосылғанда) бір уақытта миграцияны бастап, бір-біріне кедергі жасайды.
- Қолданба пайдаланушысына DDL (кесте өзгерту) құқығы беру керек болады, бұл ең аз құқық қағидасына қайшы.
- Бақылаусыз өзгерісті кері қайтару қиын.

Біздің шешім: Production-да `Database:ApplyMigrationsOnStartup = false`. Миграция жариялау кезінде, резервтік көшірмеден кейін `dotnet ef database update` немесе тексерілген `migrate.sql` арқылы бір рет қолданылады. Қолданылмаған миграция болса, қосымша `LogCritical` жазады.

**3. Қорғау кезінде жобаның қай шешімін өзгертер едіңіз және неге?**
SQLite-ты басынан PostgreSQL-мен ауыстырар едім. SQLite `DROP COLUMN` орындай алмайды да, EF Core кестені қайта құрады. Сол себепті 6-апта миграциясында қате шықты (Қате №1) және `Down` миграцияларын қолмен жазуға тура келді. Сонымен қатар SQLite бір уақыттағы жазуларды нашар көтереді. 8-аптада PostgreSQL қосылды, бірақ қазір екі миграция жинағын (SQLite + Postgres) қатар ұстау керек. Бір ғана дерекқорды таңдау жұмысты жеңілдетер еді.

## 5. Мүмкін сұрақтар және қысқа жауаптар

- **Middleware реті неге маңызды?** `UseRouting` → `UseAuthentication` → `UseAuthorization`. Аутентификация авторизациядан бұрын тұрмаса, `[Authorize]` пайдаланушыны танымайды. ExceptionHandler ең басында тұрады, сонда кейінгі барлық қатені ұстайды.
- **Құпияларды серверге қалай бересіз?** Environment variables арқылы: `ConnectionStrings__DefaultConnection`, `SeedAdmin__Password`, т.б. Олар `web.config` немесе IIS деңгейінде беріледі. Репозиторийде тек `appsettings.Local.example.json` үлгісі бар.
- **Файл жүктеу қауіпсіздігі?** ≤ 2 МБ, `.jpg/.png`, Content-Type + magic bytes тексерісі, Guid атауы, `X-Content-Type-Options: nosniff`.
- **Debugger-ді қалай қолдандыңыз?** Ерекшелік кезінде тоқтау (Exception Settings), `IdentitySeeder.SeedAsync` жолында Call Stack, Watch терезесі, EF Core SQL журналы (Қате №1).
