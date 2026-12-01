# 5-апта: Identity — қолжетімділікті тексеру нәтижелері

**Орта:** Windows 11, Visual Studio 2026, .NET 10.0.12, SQLite · **Күні:** 01.12.2026 · **URL:** http://localhost:5080
**Аккаунттар:** `admin@studentapp.kz` (Admin, appsettings.Local.json арқылы), `aidos.student@studentapp.kz` (Student, тіркелу арқылы)

| № | Сценарий | Қадамдар | Күтілетін нәтиже | Нақты нәтиже | Мәртебе | Скриншот |
|---|---|---|---|---|---|---|
| 1 | Бос форма | `/Account/Register` → бос «Тіркелу» | Әр өріс астында қате | «Email міндетті», «Аты міндетті», «Тегі міндетті», «Құпиясөз міндетті», «Құпиясөзді қайталаңыз» | ✅ Өтті | `week5/01-register-validation.png` |
| 2 | Сәйкес емес құпиясөз | Password ≠ ConfirmPassword (сервер валидациясы) | «Құпиясөздер сәйкес емес» | Серверден сол хабарлама қайтты, құпиясөз өрістері тазартылды | ✅ Өтті | `week5/02-password-mismatch.png` |
| 3 | Сәтті тіркелу | Дұрыс деректер | Тізім беті, рөл: Student | «Тіркелу сәтті өтті! Сіздің рөліңіз: Student.», навбарда `Student` белгісі | ✅ Өтті | `week5/03-register-success.png` |
| 4 | Қайталанған email | Сол email-мен қайта тіркелу | Түсінікті қате, бір рет | Алғашында хабарлама **екі рет** шықты (қате №2, 7-апта) → түзетілгеннен кейін бір рет | ✅ Өтті (түзетуден кейін) | `week5/04-duplicate-email.png` |
| 5 | Қате құпиясөзбен кіру | Дұрыс email + қате құпиясөз | Кіруге тыйым | «Email немесе құпиясөз қате.» | ✅ Өтті | `week5/05-login-wrong-password.png` |
| 6 | Кірмеген пайдаланушы | Шығып, `/Students` ашу | Login бетіне бағыттау | `/Account/Login?ReturnUrl=%2FStudents` | ✅ Өтті | `week5/06-unauthorized-redirect.png` |
| 7 | Student → Delete | Student ретінде `/Students/Delete/1` | 403 AccessDenied | `/Account/AccessDenied?ReturnUrl=%2FStudents%2FDelete%2F1`, «403 — Қолжетімділікке тыйым салынған» | ✅ Өтті | `week5/07-student-access-denied.png` |
| 8 | Admin → Delete | Admin ретінде «Жою» → «Иә, жою» | Жазба жойылады | «Ким Тимур» жойылды, тізімде жоқ | ✅ Өтті | `week5/08-admin-delete-confirm.png`, `week5/09-admin-deleted.png` |
| 9 | Logout | Навбардағы «Шығу» (POST форма) | POST, басты бетке оралу | Басты бет, навбарда «Кіру/Тіркелу»; `GET /Account/Logout` → **405** | ✅ Өтті | `week5/10-after-logout.png` |

**Қорытынды:** 9/9 сценарий өтті. Бір ақау табылып түзетілді (email қайталанғанда хабарламаның екі рет шығуы).
