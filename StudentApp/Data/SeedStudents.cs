using StudentApp.Models;

namespace StudentApp.Data;

// Бастапқы тесттік деректер (HasData). 12 жазба — пагинацияны (5 жазба/бет) тексеру үшін.
public static class SeedStudents
{
    public static readonly Student[] All =
    {
        new Student { Id = 1, FirstName = "Нұрлан", LastName = "Әлібек", Specialty = "Ақпараттық жүйелер", Group = "ИСК243", Course = 3, SearchIndex = "нұрлан әлібек ақпараттық жүйелер" },
        new Student { Id = 2, FirstName = "Айгерім", LastName = "Серікова", Specialty = "Ақпараттық жүйелер", Group = "ИСК243", Course = 3, SearchIndex = "айгерім серікова ақпараттық жүйелер" },
        new Student { Id = 3, FirstName = "Дамир", LastName = "Төлеген", Specialty = "Есептеу техникасы", Group = "ВТ241", Course = 3, SearchIndex = "дамир төлеген есептеу техникасы" },
        new Student { Id = 4, FirstName = "Жанель", LastName = "Мұратова", Specialty = "Ақпараттық қауіпсіздік", Group = "ИБ242", Course = 2, SearchIndex = "жанель мұратова ақпараттық қауіпсіздік" },
        new Student { Id = 5, FirstName = "Арман", LastName = "Қасымов", Specialty = "Бағдарламалық инженерия", Group = "ПИ231", Course = 4, SearchIndex = "арман қасымов бағдарламалық инженерия" },
        new Student { Id = 6, FirstName = "Мадина", LastName = "Ахметова", Specialty = "Ақпараттық жүйелер", Group = "ИСК243", Course = 3, SearchIndex = "мадина ахметова ақпараттық жүйелер" },
        new Student { Id = 7, FirstName = "Ерлан", LastName = "Бекұлы", Specialty = "Есептеу техникасы", Group = "ВТ241", Course = 3, SearchIndex = "ерлан бекұлы есептеу техникасы" },
        new Student { Id = 8, FirstName = "Аружан", LastName = "Сапарова", Specialty = "Бағдарламалық инженерия", Group = "ПИ251", Course = 1, SearchIndex = "аружан сапарова бағдарламалық инженерия" },
        new Student { Id = 9, FirstName = "Тимур", LastName = "Ким", Specialty = "Ақпараттық қауіпсіздік", Group = "ИБ242", Course = 2, SearchIndex = "тимур ким ақпараттық қауіпсіздік" },
        new Student { Id = 10, FirstName = "Дана", LastName = "Оспанова", Specialty = "Ақпараттық жүйелер", Group = "ИСК243", Course = 3, SearchIndex = "дана оспанова ақпараттық жүйелер" },
        new Student { Id = 11, FirstName = "Ғалым", LastName = "Жақсылықов", Specialty = "Бағдарламалық инженерия", Group = "ПИ231", Course = 4, SearchIndex = "ғалым жақсылықов бағдарламалық инженерия" },
        new Student { Id = 12, FirstName = "Әсем", LastName = "Нұрғалиева", Specialty = "Есептеу техникасы", Group = "ВТ251", Course = 1, SearchIndex = "әсем нұрғалиева есептеу техникасы" },
    };
}
