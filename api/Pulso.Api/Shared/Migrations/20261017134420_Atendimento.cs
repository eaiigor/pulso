using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Pulso.Api.Shared.Migrations
{
    /// <inheritdoc />
    public partial class Atendimento : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Sala",
                table: "Profissionais",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ChamadoEm",
                table: "Agendamentos",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ChegouEm",
                table: "Agendamentos",
                type: "timestamp with time zone",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Sala",
                table: "Profissionais");

            migrationBuilder.DropColumn(
                name: "ChamadoEm",
                table: "Agendamentos");

            migrationBuilder.DropColumn(
                name: "ChegouEm",
                table: "Agendamentos");
        }
    }
}
