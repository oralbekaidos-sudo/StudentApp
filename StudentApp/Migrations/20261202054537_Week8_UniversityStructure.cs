using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace StudentApp.Migrations
{
    /// <inheritdoc />
    public partial class Week8_UniversityStructure : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // ЕСКЕРТУ: генератор Course бағанын IsArchived деп қайта атауды ұсынды — бұл барлық студентті
            // "мұрағатта" етер еді. Оның орнына жаңа баған қосылады, ал ескі Group/Specialty/Course
            // бағандары деректер Groups кестесіне көшірілгеннен КЕЙІН (Up соңында) өшіріледі.
            migrationBuilder.AddColumn<bool>(
                name: "IsArchived",
                table: "Students",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "ArchiveReason",
                table: "Students",
                type: "TEXT",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ArchivedAtUtc",
                table: "Students",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Email",
                table: "Students",
                type: "TEXT",
                maxLength: 256,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "GroupId",
                table: "Students",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "UserId",
                table: "Students",
                type: "TEXT",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "AuditLogs",
                columns: table => new
                {
                    Id = table.Column<long>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    TimestampUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    UserName = table.Column<string>(type: "TEXT", maxLength: 256, nullable: true),
                    Action = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    EntityType = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    EntityId = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    Changes = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AuditLogs", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Faculties",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Name = table.Column<string>(type: "TEXT", maxLength: 150, nullable: false),
                    ShortName = table.Column<string>(type: "TEXT", maxLength: 20, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Faculties", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Subjects",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Code = table.Column<string>(type: "TEXT", maxLength: 20, nullable: true),
                    Name = table.Column<string>(type: "TEXT", maxLength: 150, nullable: false),
                    Credits = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Subjects", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Specialties",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Code = table.Column<string>(type: "TEXT", maxLength: 20, nullable: true),
                    Name = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    FacultyId = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Specialties", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Specialties_Faculties_FacultyId",
                        column: x => x.FacultyId,
                        principalTable: "Faculties",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Teachers",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    FirstName = table.Column<string>(type: "TEXT", maxLength: 50, nullable: false),
                    LastName = table.Column<string>(type: "TEXT", maxLength: 50, nullable: false),
                    Position = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                    Email = table.Column<string>(type: "TEXT", maxLength: 256, nullable: false),
                    FacultyId = table.Column<int>(type: "INTEGER", nullable: true),
                    UserId = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Teachers", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Teachers_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_Teachers_Faculties_FacultyId",
                        column: x => x.FacultyId,
                        principalTable: "Faculties",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "Groups",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Name = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    Course = table.Column<int>(type: "INTEGER", nullable: false),
                    SpecialtyId = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Groups", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Groups_Specialties_SpecialtyId",
                        column: x => x.SpecialtyId,
                        principalTable: "Specialties",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Announcements",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Title = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    Body = table.Column<string>(type: "TEXT", maxLength: 4000, nullable: false),
                    Audience = table.Column<int>(type: "INTEGER", nullable: false),
                    FacultyId = table.Column<int>(type: "INTEGER", nullable: true),
                    Course = table.Column<int>(type: "INTEGER", nullable: true),
                    GroupId = table.Column<int>(type: "INTEGER", nullable: true),
                    AuthorId = table.Column<string>(type: "TEXT", nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Announcements", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Announcements_AspNetUsers_AuthorId",
                        column: x => x.AuthorId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_Announcements_Faculties_FacultyId",
                        column: x => x.FacultyId,
                        principalTable: "Faculties",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Announcements_Groups_GroupId",
                        column: x => x.GroupId,
                        principalTable: "Groups",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TeachingAssignments",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    SubjectId = table.Column<int>(type: "INTEGER", nullable: false),
                    GroupId = table.Column<int>(type: "INTEGER", nullable: false),
                    TeacherId = table.Column<int>(type: "INTEGER", nullable: false),
                    AcademicYear = table.Column<string>(type: "TEXT", maxLength: 9, nullable: false),
                    Semester = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TeachingAssignments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TeachingAssignments_Groups_GroupId",
                        column: x => x.GroupId,
                        principalTable: "Groups",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TeachingAssignments_Subjects_SubjectId",
                        column: x => x.SubjectId,
                        principalTable: "Subjects",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TeachingAssignments_Teachers_TeacherId",
                        column: x => x.TeacherId,
                        principalTable: "Teachers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Attendance",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    TeachingAssignmentId = table.Column<int>(type: "INTEGER", nullable: false),
                    StudentId = table.Column<int>(type: "INTEGER", nullable: false),
                    Date = table.Column<DateOnly>(type: "TEXT", nullable: false),
                    Status = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Attendance", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Attendance_Students_StudentId",
                        column: x => x.StudentId,
                        principalTable: "Students",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Attendance_TeachingAssignments_TeachingAssignmentId",
                        column: x => x.TeachingAssignmentId,
                        principalTable: "TeachingAssignments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Grades",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    TeachingAssignmentId = table.Column<int>(type: "INTEGER", nullable: false),
                    StudentId = table.Column<int>(type: "INTEGER", nullable: false),
                    Rk1 = table.Column<int>(type: "INTEGER", nullable: true),
                    Rk2 = table.Column<int>(type: "INTEGER", nullable: true),
                    Exam = table.Column<int>(type: "INTEGER", nullable: true),
                    UpdatedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Grades", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Grades_Students_StudentId",
                        column: x => x.StudentId,
                        principalTable: "Students",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Grades_TeachingAssignments_TeachingAssignmentId",
                        column: x => x.TeachingAssignmentId,
                        principalTable: "TeachingAssignments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ScheduleEntries",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    TeachingAssignmentId = table.Column<int>(type: "INTEGER", nullable: false),
                    DayOfWeek = table.Column<int>(type: "INTEGER", nullable: false),
                    StartTime = table.Column<TimeOnly>(type: "TEXT", nullable: false),
                    EndTime = table.Column<TimeOnly>(type: "TEXT", nullable: false),
                    Room = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    LessonType = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ScheduleEntries", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ScheduleEntries_TeachingAssignments_TeachingAssignmentId",
                        column: x => x.TeachingAssignmentId,
                        principalTable: "TeachingAssignments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                table: "Faculties",
                columns: new[] { "Id", "Name", "ShortName" },
                values: new object[,]
                {
                    { 1, "Ақпараттық технологиялар факультеті", "АТФ" },
                    { 2, "Инженерлік факультет", "ИФ" }
                });

            migrationBuilder.UpdateData(
                table: "Students",
                keyColumn: "Id",
                keyValue: 1,
                columns: new[] { "ArchiveReason", "ArchivedAtUtc", "Email", "GroupId", "IsArchived", "SearchIndex", "UserId" },
                values: new object[] { null, null, null, 1, false, "нұрлан әлібек ақпараттық жүйелер иск243", null });

            migrationBuilder.UpdateData(
                table: "Students",
                keyColumn: "Id",
                keyValue: 2,
                columns: new[] { "ArchiveReason", "ArchivedAtUtc", "Email", "GroupId", "IsArchived", "SearchIndex", "UserId" },
                values: new object[] { null, null, null, 1, false, "айгерім серікова ақпараттық жүйелер иск243", null });

            migrationBuilder.UpdateData(
                table: "Students",
                keyColumn: "Id",
                keyValue: 3,
                columns: new[] { "ArchiveReason", "ArchivedAtUtc", "Email", "GroupId", "IsArchived", "SearchIndex", "UserId" },
                values: new object[] { null, null, null, 2, false, "дамир төлеген есептеу техникасы вт241", null });

            migrationBuilder.UpdateData(
                table: "Students",
                keyColumn: "Id",
                keyValue: 4,
                columns: new[] { "ArchiveReason", "ArchivedAtUtc", "Email", "GroupId", "IsArchived", "SearchIndex", "UserId" },
                values: new object[] { null, null, null, 3, false, "жанель мұратова ақпараттық қауіпсіздік иб242", null });

            migrationBuilder.UpdateData(
                table: "Students",
                keyColumn: "Id",
                keyValue: 5,
                columns: new[] { "ArchiveReason", "ArchivedAtUtc", "Email", "GroupId", "IsArchived", "SearchIndex", "UserId" },
                values: new object[] { null, null, null, 4, false, "арман қасымов бағдарламалық инженерия пи231", null });

            migrationBuilder.UpdateData(
                table: "Students",
                keyColumn: "Id",
                keyValue: 6,
                columns: new[] { "ArchiveReason", "ArchivedAtUtc", "Email", "GroupId", "IsArchived", "SearchIndex", "UserId" },
                values: new object[] { null, null, null, 1, false, "мадина ахметова ақпараттық жүйелер иск243", null });

            migrationBuilder.UpdateData(
                table: "Students",
                keyColumn: "Id",
                keyValue: 7,
                columns: new[] { "ArchiveReason", "ArchivedAtUtc", "Email", "GroupId", "IsArchived", "SearchIndex", "UserId" },
                values: new object[] { null, null, null, 2, false, "ерлан бекұлы есептеу техникасы вт241", null });

            migrationBuilder.UpdateData(
                table: "Students",
                keyColumn: "Id",
                keyValue: 8,
                columns: new[] { "ArchiveReason", "ArchivedAtUtc", "Email", "GroupId", "IsArchived", "SearchIndex", "UserId" },
                values: new object[] { null, null, null, 5, false, "аружан сапарова бағдарламалық инженерия пи251", null });

            migrationBuilder.UpdateData(
                table: "Students",
                keyColumn: "Id",
                keyValue: 9,
                columns: new[] { "ArchiveReason", "ArchivedAtUtc", "Email", "GroupId", "IsArchived", "SearchIndex", "UserId" },
                values: new object[] { null, null, null, 3, false, "тимур ким ақпараттық қауіпсіздік иб242", null });

            migrationBuilder.UpdateData(
                table: "Students",
                keyColumn: "Id",
                keyValue: 10,
                columns: new[] { "ArchiveReason", "ArchivedAtUtc", "Email", "GroupId", "IsArchived", "SearchIndex", "UserId" },
                values: new object[] { null, null, null, 1, false, "дана оспанова ақпараттық жүйелер иск243", null });

            migrationBuilder.UpdateData(
                table: "Students",
                keyColumn: "Id",
                keyValue: 11,
                columns: new[] { "ArchiveReason", "ArchivedAtUtc", "Email", "GroupId", "IsArchived", "SearchIndex", "UserId" },
                values: new object[] { null, null, null, 4, false, "ғалым жақсылықов бағдарламалық инженерия пи231", null });

            migrationBuilder.UpdateData(
                table: "Students",
                keyColumn: "Id",
                keyValue: 12,
                columns: new[] { "ArchiveReason", "ArchivedAtUtc", "Email", "GroupId", "IsArchived", "SearchIndex", "UserId" },
                values: new object[] { null, null, null, 6, false, "әсем нұрғалиева есептеу техникасы вт251", null });

            migrationBuilder.InsertData(
                table: "Specialties",
                columns: new[] { "Id", "Code", "FacultyId", "Name" },
                values: new object[,]
                {
                    { 1, "АЖ", 1, "Ақпараттық жүйелер" },
                    { 2, "ЕТ", 2, "Есептеу техникасы" },
                    { 3, "АҚ", 1, "Ақпараттық қауіпсіздік" },
                    { 4, "БИ", 1, "Бағдарламалық инженерия" }
                });

            migrationBuilder.InsertData(
                table: "Groups",
                columns: new[] { "Id", "Course", "Name", "SpecialtyId" },
                values: new object[,]
                {
                    { 1, 3, "ИСК243", 1 },
                    { 2, 3, "ВТ241", 2 },
                    { 3, 2, "ИБ242", 3 },
                    { 4, 4, "ПИ231", 4 },
                    { 5, 1, "ПИ251", 4 },
                    { 6, 1, "ВТ251", 2 }
                });

            // Seed-те жоқ (пайдаланушы қосқан) студенттердің мамандығы мен тобын жаңа кестелерге көшіру.
            // Белгісіз мамандық 1-факультетке жатқызылады; Admin кейін өзгерте алады.
            migrationBuilder.Sql(@"
INSERT INTO Specialties (Name, Code, FacultyId)
SELECT DISTINCT s.Specialty, NULL, 1 FROM Students s
WHERE s.Specialty <> '' AND s.Specialty NOT IN (SELECT Name FROM Specialties);

INSERT INTO Groups (Name, Course, SpecialtyId)
SELECT x.Grp, x.Course, sp.Id
FROM (SELECT s.""Group"" AS Grp, MAX(s.Course) AS Course, MIN(s.Specialty) AS Spec
      FROM Students s
      WHERE s.""Group"" <> '' AND s.""Group"" NOT IN (SELECT Name FROM Groups)
      GROUP BY s.""Group"") x
JOIN Specialties sp ON sp.Name = x.Spec;

UPDATE Students SET GroupId = (SELECT g.Id FROM Groups g WHERE g.Name = Students.""Group"")
WHERE EXISTS (SELECT 1 FROM Groups g WHERE g.Name = Students.""Group"");

UPDATE Students SET GroupId = 1 WHERE GroupId = 0;
");

            migrationBuilder.DropColumn(name: "Group", table: "Students");
            migrationBuilder.DropColumn(name: "Specialty", table: "Students");
            migrationBuilder.DropColumn(name: "Course", table: "Students");

            migrationBuilder.CreateIndex(
                name: "IX_Students_Email",
                table: "Students",
                column: "Email",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Students_GroupId",
                table: "Students",
                column: "GroupId");

            migrationBuilder.CreateIndex(
                name: "IX_Students_IsArchived",
                table: "Students",
                column: "IsArchived");

            migrationBuilder.CreateIndex(
                name: "IX_Students_UserId",
                table: "Students",
                column: "UserId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Announcements_AuthorId",
                table: "Announcements",
                column: "AuthorId");

            migrationBuilder.CreateIndex(
                name: "IX_Announcements_CreatedAtUtc",
                table: "Announcements",
                column: "CreatedAtUtc");

            migrationBuilder.CreateIndex(
                name: "IX_Announcements_FacultyId",
                table: "Announcements",
                column: "FacultyId");

            migrationBuilder.CreateIndex(
                name: "IX_Announcements_GroupId",
                table: "Announcements",
                column: "GroupId");

            migrationBuilder.CreateIndex(
                name: "IX_Attendance_StudentId",
                table: "Attendance",
                column: "StudentId");

            migrationBuilder.CreateIndex(
                name: "IX_Attendance_TeachingAssignmentId_StudentId_Date",
                table: "Attendance",
                columns: new[] { "TeachingAssignmentId", "StudentId", "Date" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AuditLogs_EntityType_EntityId",
                table: "AuditLogs",
                columns: new[] { "EntityType", "EntityId" });

            migrationBuilder.CreateIndex(
                name: "IX_AuditLogs_TimestampUtc",
                table: "AuditLogs",
                column: "TimestampUtc");

            migrationBuilder.CreateIndex(
                name: "IX_Faculties_Name",
                table: "Faculties",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Grades_StudentId",
                table: "Grades",
                column: "StudentId");

            migrationBuilder.CreateIndex(
                name: "IX_Grades_TeachingAssignmentId_StudentId",
                table: "Grades",
                columns: new[] { "TeachingAssignmentId", "StudentId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Groups_Name",
                table: "Groups",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Groups_SpecialtyId",
                table: "Groups",
                column: "SpecialtyId");

            migrationBuilder.CreateIndex(
                name: "IX_ScheduleEntries_DayOfWeek_Room",
                table: "ScheduleEntries",
                columns: new[] { "DayOfWeek", "Room" });

            migrationBuilder.CreateIndex(
                name: "IX_ScheduleEntries_TeachingAssignmentId",
                table: "ScheduleEntries",
                column: "TeachingAssignmentId");

            migrationBuilder.CreateIndex(
                name: "IX_Specialties_FacultyId",
                table: "Specialties",
                column: "FacultyId");

            migrationBuilder.CreateIndex(
                name: "IX_Specialties_Name",
                table: "Specialties",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Teachers_Email",
                table: "Teachers",
                column: "Email",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Teachers_FacultyId",
                table: "Teachers",
                column: "FacultyId");

            migrationBuilder.CreateIndex(
                name: "IX_Teachers_UserId",
                table: "Teachers",
                column: "UserId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TeachingAssignments_GroupId",
                table: "TeachingAssignments",
                column: "GroupId");

            migrationBuilder.CreateIndex(
                name: "IX_TeachingAssignments_SubjectId_GroupId_AcademicYear_Semester",
                table: "TeachingAssignments",
                columns: new[] { "SubjectId", "GroupId", "AcademicYear", "Semester" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TeachingAssignments_TeacherId",
                table: "TeachingAssignments",
                column: "TeacherId");

            migrationBuilder.AddForeignKey(
                name: "FK_Students_AspNetUsers_UserId",
                table: "Students",
                column: "UserId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_Students_Groups_GroupId",
                table: "Students",
                column: "GroupId",
                principalTable: "Groups",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Қолмен жазылған: EF-тің SQLite кестені қайта құруы транзакция соңында орындалады, сондықтан
            // Groups кестесін өшіргенде Students-тағы FK қатеге әкеледі. Алдымен Students ескі (6-апта)
            // пішінінде қайта құрылады, мәндер Groups/Specialties кестелерінен алынады, содан кейін ғана
            // жаңа кестелер өшіріледі.
            migrationBuilder.Sql(@"
CREATE TABLE ""Students_week6"" (
    ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_Students"" PRIMARY KEY AUTOINCREMENT,
    ""Course"" INTEGER NOT NULL,
    ""FirstName"" TEXT NOT NULL,
    ""Group"" TEXT NOT NULL,
    ""LastName"" TEXT NOT NULL,
    ""ProfileImagePath"" TEXT NULL,
    ""SearchIndex"" TEXT NOT NULL,
    ""Specialty"" TEXT NOT NULL
);
INSERT INTO ""Students_week6"" (""Id"", ""Course"", ""FirstName"", ""Group"", ""LastName"", ""ProfileImagePath"", ""SearchIndex"", ""Specialty"")
SELECT s.""Id"", COALESCE(g.""Course"", 1), s.""FirstName"", COALESCE(g.""Name"", ''), s.""LastName"",
       s.""ProfileImagePath"", s.""SearchIndex"", COALESCE(sp.""Name"", '')
FROM ""Students"" s
LEFT JOIN ""Groups"" g ON g.""Id"" = s.""GroupId""
LEFT JOIN ""Specialties"" sp ON sp.""Id"" = g.""SpecialtyId"";
");

            migrationBuilder.DropTable(name: "Announcements");
            migrationBuilder.DropTable(name: "Attendance");
            migrationBuilder.DropTable(name: "AuditLogs");
            migrationBuilder.DropTable(name: "Grades");
            migrationBuilder.DropTable(name: "ScheduleEntries");
            migrationBuilder.DropTable(name: "TeachingAssignments");

            migrationBuilder.Sql(@"
DROP TABLE ""Students"";
ALTER TABLE ""Students_week6"" RENAME TO ""Students"";
CREATE INDEX ""IX_Students_SearchIndex"" ON ""Students"" (""SearchIndex"");
");

            migrationBuilder.DropTable(name: "Groups");
            migrationBuilder.DropTable(name: "Subjects");
            migrationBuilder.DropTable(name: "Teachers");
            migrationBuilder.DropTable(name: "Specialties");
            migrationBuilder.DropTable(name: "Faculties");
        }
    }
}
