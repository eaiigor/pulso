using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Pulso.Api.Shared.Migrations
{
    /// <inheritdoc />
    public partial class AtendimentoEGuias : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateSequence<int>(
                name: "NumeroGuia");

            migrationBuilder.AddColumn<string>(
                name: "Cbo",
                table: "Profissionais",
                type: "character varying(6)",
                maxLength: 6,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "Anotacao",
                table: "Agendamentos",
                type: "character varying(4000)",
                maxLength: 4000,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "AtendidoEm",
                table: "Agendamentos",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "Guias",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Numero = table.Column<int>(type: "integer", nullable: false),
                    AgendamentoId = table.Column<Guid>(type: "uuid", nullable: false),
                    Valor = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                    GeradaEm = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Xml = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Guias", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Guias_Agendamentos_AgendamentoId",
                        column: x => x.AgendamentoId,
                        principalTable: "Agendamentos",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Guias_AgendamentoId",
                table: "Guias",
                column: "AgendamentoId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Guias_Numero",
                table: "Guias",
                column: "Numero",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Guias");

            migrationBuilder.DropColumn(
                name: "Cbo",
                table: "Profissionais");

            migrationBuilder.DropColumn(
                name: "Anotacao",
                table: "Agendamentos");

            migrationBuilder.DropColumn(
                name: "AtendidoEm",
                table: "Agendamentos");

            migrationBuilder.DropSequence(
                name: "NumeroGuia");
        }
    }
}
