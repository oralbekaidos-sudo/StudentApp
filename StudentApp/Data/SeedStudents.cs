using StudentApp.Models;

namespace StudentApp.Data;

// Бастапқы деректер (HasData): университет құрылымы және 12 тесттік студент (пагинация, 5 жазба/бет).
// SearchIndex = Student.BuildSearchIndex(аты, тегі, мамандығы, тобы) — HasData тұрақты мән талап етеді.
public static class SeedStudents
{
    public static readonly Faculty[] Faculties =
    {
        new Faculty { Id = 1, Name = "Ақпараттық технологиялар факультеті", ShortName = "АТФ" },
        new Faculty { Id = 2, Name = "Инженерлік факультет", ShortName = "ИФ" },
    };

    public static readonly Specialty[] Specialties =
    {
        new Specialty { Id = 1, Code = "АЖ", Name = "Ақпараттық жүйелер", FacultyId = 1 },
        new Specialty { Id = 2, Code = "ЕТ", Name = "Есептеу техникасы", FacultyId = 2 },
        new Specialty { Id = 3, Code = "АҚ", Name = "Ақпараттық қауіпсіздік", FacultyId = 1 },
        new Specialty { Id = 4, Code = "БИ", Name = "Бағдарламалық инженерия", FacultyId = 1 },
    };

    public static readonly StudyGroup[] Groups =
    {
        new StudyGroup { Id = 1, Name = "ИСК243", Course = 3, SpecialtyId = 1 },
        new StudyGroup { Id = 2, Name = "ВТ241", Course = 3, SpecialtyId = 2 },
        new StudyGroup { Id = 3, Name = "ИБ242", Course = 2, SpecialtyId = 3 },
        new StudyGroup { Id = 4, Name = "ПИ231", Course = 4, SpecialtyId = 4 },
        new StudyGroup { Id = 5, Name = "ПИ251", Course = 1, SpecialtyId = 4 },
        new StudyGroup { Id = 6, Name = "ВТ251", Course = 1, SpecialtyId = 2 },
    };

    public static readonly Student[] All =
    {
        new Student { Id = 1, FirstName = "Нұрлан", LastName = "Әлібек", GroupId = 1, SearchIndex = "нұрлан әлібек ақпараттық жүйелер иск243" },
        new Student { Id = 2, FirstName = "Айгерім", LastName = "Серікова", GroupId = 1, SearchIndex = "айгерім серікова ақпараттық жүйелер иск243" },
        new Student { Id = 3, FirstName = "Дамир", LastName = "Төлеген", GroupId = 2, SearchIndex = "дамир төлеген есептеу техникасы вт241" },
        new Student { Id = 4, FirstName = "Жанель", LastName = "Мұратова", GroupId = 3, SearchIndex = "жанель мұратова ақпараттық қауіпсіздік иб242" },
        new Student { Id = 5, FirstName = "Арман", LastName = "Қасымов", GroupId = 4, SearchIndex = "арман қасымов бағдарламалық инженерия пи231" },
        new Student { Id = 6, FirstName = "Мадина", LastName = "Ахметова", GroupId = 1, SearchIndex = "мадина ахметова ақпараттық жүйелер иск243" },
        new Student { Id = 7, FirstName = "Ерлан", LastName = "Бекұлы", GroupId = 2, SearchIndex = "ерлан бекұлы есептеу техникасы вт241" },
        new Student { Id = 8, FirstName = "Аружан", LastName = "Сапарова", GroupId = 5, SearchIndex = "аружан сапарова бағдарламалық инженерия пи251" },
        new Student { Id = 9, FirstName = "Тимур", LastName = "Ким", GroupId = 3, SearchIndex = "тимур ким ақпараттық қауіпсіздік иб242" },
        new Student { Id = 10, FirstName = "Дана", LastName = "Оспанова", GroupId = 1, SearchIndex = "дана оспанова ақпараттық жүйелер иск243" },
        new Student { Id = 11, FirstName = "Ғалым", LastName = "Жақсылықов", GroupId = 4, SearchIndex = "ғалым жақсылықов бағдарламалық инженерия пи231" },
        new Student { Id = 12, FirstName = "Әсем", LastName = "Нұрғалиева", GroupId = 6, SearchIndex = "әсем нұрғалиева есептеу техникасы вт251" },
    };
}
