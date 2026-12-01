using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StudentApp.Migrations
{
    /// <summary>
    /// 6-апта (2/2, деректер): пагинацияны тексеруге арналған 12 тесттік студент және іздеу индексі.
    /// </summary>
    public partial class Week6_SeedStudents : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.InsertData(
                table: "Students",
                columns: new[] { "Id", "Course", "FirstName", "Group", "LastName", "ProfileImagePath", "SearchIndex", "Specialty" },
                values: new object[,]
                {
                    { 1, 3, "Нұрлан", "ИСК243", "Әлібек", null, "нұрлан әлібек ақпараттық жүйелер", "Ақпараттық жүйелер" },
                    { 2, 3, "Айгерім", "ИСК243", "Серікова", null, "айгерім серікова ақпараттық жүйелер", "Ақпараттық жүйелер" },
                    { 3, 3, "Дамир", "ВТ241", "Төлеген", null, "дамир төлеген есептеу техникасы", "Есептеу техникасы" },
                    { 4, 2, "Жанель", "ИБ242", "Мұратова", null, "жанель мұратова ақпараттық қауіпсіздік", "Ақпараттық қауіпсіздік" },
                    { 5, 4, "Арман", "ПИ231", "Қасымов", null, "арман қасымов бағдарламалық инженерия", "Бағдарламалық инженерия" },
                    { 6, 3, "Мадина", "ИСК243", "Ахметова", null, "мадина ахметова ақпараттық жүйелер", "Ақпараттық жүйелер" },
                    { 7, 3, "Ерлан", "ВТ241", "Бекұлы", null, "ерлан бекұлы есептеу техникасы", "Есептеу техникасы" },
                    { 8, 1, "Аружан", "ПИ251", "Сапарова", null, "аружан сапарова бағдарламалық инженерия", "Бағдарламалық инженерия" },
                    { 9, 2, "Тимур", "ИБ242", "Ким", null, "тимур ким ақпараттық қауіпсіздік", "Ақпараттық қауіпсіздік" },
                    { 10, 3, "Дана", "ИСК243", "Оспанова", null, "дана оспанова ақпараттық жүйелер", "Ақпараттық жүйелер" },
                    { 11, 4, "Ғалым", "ПИ231", "Жақсылықов", null, "ғалым жақсылықов бағдарламалық инженерия", "Бағдарламалық инженерия" },
                    { 12, 1, "Әсем", "ВТ251", "Нұрғалиева", null, "әсем нұрғалиева есептеу техникасы", "Есептеу техникасы" }
                });

            migrationBuilder.CreateIndex(name: "IX_Students_SearchIndex", table: "Students", column: "SearchIndex");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(name: "IX_Students_SearchIndex", table: "Students");
            migrationBuilder.DeleteData(table: "Students", keyColumn: "Id",
                keyValues: new object[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12 });
        }
    }
}
