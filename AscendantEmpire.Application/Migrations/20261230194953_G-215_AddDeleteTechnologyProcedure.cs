using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AscendantEmpire.Application.Migrations
{
    /// <summary>
    /// Adds the development procedure that deletes a technology removed from the seed.
    /// </summary>
    /// <remarks>To change the procedure, add a new migration holding the full <c>CREATE OR ALTER</c>. How to run it is in <c>docs/technology-tree-repairs.md</c>.</remarks>
    public partial class G215_AddDeleteTechnologyProcedure : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // EXEC gives CREATE PROCEDURE its own batch, which a generated migration script needs.
            migrationBuilder.Sql("""
                EXEC(N'CREATE OR ALTER PROCEDURE technology.DeleteTechnology
                    @Code nvarchar(100)
                AS
                BEGIN
                    SET NOCOUNT ON;
                    SET XACT_ABORT ON;

                    DECLARE @Id int = (SELECT Id FROM technology.Technology WHERE Code = @Code);

                    IF @Id IS NULL
                    BEGIN
                        THROW 50000, ''No technology has that code.'', 1;
                    END;

                    BEGIN TRANSACTION;

                    UPDATE technology.PlayerResearchState SET CurrentTechnologyId = NULL WHERE CurrentTechnologyId = @Id;
                    UPDATE technology.PlayerResearchState SET NextTechnologyId = NULL WHERE NextTechnologyId = @Id;
                    DELETE FROM technology.PlayerTechnology WHERE TechnologyId = @Id;

                    DELETE FROM technology.TechnologyExperienceType WHERE TechnologyId = @Id;
                    DELETE FROM technology.TechnologyGrant WHERE TechnologyId = @Id;
                    DELETE FROM technology.TechnologyYieldModifierGrant WHERE TechnologyId = @Id;
                    DELETE FROM technology.TechnologyOfficerRankGrant WHERE TechnologyId = @Id;
                    DELETE FROM technology.TechnologyPrerequisite WHERE TechnologyId = @Id OR PrerequisiteTechnologyId = @Id;
                    DELETE FROM technology.TechnologyRequirement WHERE TechnologyId = @Id;
                    DELETE FROM technology.TechnologyAcquisitionCost WHERE TechnologyId = @Id;

                    DELETE FROM technology.Technology WHERE Id = @Id;

                    COMMIT;
                END;');
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP PROCEDURE IF EXISTS technology.DeleteTechnology;");
        }
    }
}
