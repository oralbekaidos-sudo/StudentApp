using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StudentApp.Migrations
{
    /// <summary>
    /// 6-апта (1/2, схема): Student моделі кеңейтілді — FirstName/LastName/Specialty (іздеу үшін),
    /// ProfileImagePath (аватар, nullable) және SearchIndex (кириллицаға регистрсіз іздеу).
    /// </summary>
    public partial class Week6_StudentProfileSearch : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Ескі 4 тесттік жазба өшіріледі; жаңа 12 жазба келесі миграцияда (Week6_SeedStudents) қосылады.
            // Себебі: SQLite-та DropColumn кестені қайта құру (rebuild) арқылы миграция соңында орындалады,
            // сондықтан осы миграциядағы InsertData әлі жойылмаған FullName бағанына тап болады.
            migrationBuilder.DeleteData(table: "Students", keyColumn: "Id", keyValues: new object[] { 1, 2, 3, 4 });

            migrationBuilder.DropColumn(name: "FullName", table: "Students");

            migrationBuilder.AddColumn<string>(
                name: "FirstName", table: "Students", type: "TEXT", maxLength: 50, nullable: false, defaultValue: "");
            migrationBuilder.AddColumn<string>(
                name: "LastName", table: "Students", type: "TEXT", maxLength: 50, nullable: false, defaultValue: "");
            migrationBuilder.AddColumn<string>(
                name: "Specialty", table: "Students", type: "TEXT", maxLength: 100, nullable: false, defaultValue: "");
            migrationBuilder.AddColumn<string>(
                name: "ProfileImagePath", table: "Students", type: "TEXT", maxLength: 260, nullable: true);
            migrationBuilder.AddColumn<string>(
                name: "SearchIndex", table: "Students", type: "TEXT", maxLength: 220, nullable: false, defaultValue: "");

        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {

            migrationBuilder.DropColumn(name: "FirstName", table: "Students");
            migrationBuilder.DropColumn(name: "LastName", table: "Students");
            migrationBuilder.DropColumn(name: "Specialty", table: "Students");
            migrationBuilder.DropColumn(name: "ProfileImagePath", table: "Students");
            migrationBuilder.DropColumn(name: "SearchIndex", table: "Students");

            migrationBuilder.AddColumn<string>(
                name: "FullName", table: "Students", type: "TEXT", maxLength: 100, nullable: false, defaultValue: "");

            migrationBuilder.InsertData(
                table: "Students",
                columns: new[] { "Id", "Course", "FullName", "Group" },
                values: new object[,]
                {
                    { 1, 3, "Әлібек Нұрлан", "ИСК243" },
                    { 2, 3, "Серікова Айгерім", "ИСК243" },
                    { 3, 3, "Төлеген Дамир", "ИСК243" },
                    { 4, 3, "Мұратова Жанель", "ИСК243" }
                });
        }
    }
}
