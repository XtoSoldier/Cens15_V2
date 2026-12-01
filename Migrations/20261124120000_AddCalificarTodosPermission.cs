using CENS15_V2.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace CENS15_V2.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20261124120000_AddCalificarTodosPermission")]
public class AddCalificarTodosPermission : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            INSERT INTO "Responsibilities" ("Id", "Name", "Description")
            SELECT 'e61727ed-879a-430a-a811-09c5ea2eadf2'::uuid, 'Calificaciones.CalificarTodos',
                'Permite consultar y cargar calificaciones de todos los cursos y materias sin asignacion docente.'
            WHERE NOT EXISTS (SELECT 1 FROM "Responsibilities" WHERE "Name" = 'Calificaciones.CalificarTodos');
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            DELETE FROM "RoleResponsibility" WHERE "ResponsibilityId" = 'e61727ed-879a-430a-a811-09c5ea2eadf2'::uuid;
            DELETE FROM "Responsibilities" WHERE "Id" = 'e61727ed-879a-430a-a811-09c5ea2eadf2'::uuid
                AND "Name" = 'Calificaciones.CalificarTodos';
            """);
    }
}
