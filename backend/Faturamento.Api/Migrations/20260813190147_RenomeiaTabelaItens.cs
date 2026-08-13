using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Faturamento.Api.Migrations
{
    /// <inheritdoc />
    public partial class RenomeiaTabelaItens : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_NotaFiscalItem_NotasFiscais_NotaFiscalId",
                table: "NotaFiscalItem");

            migrationBuilder.DropPrimaryKey(
                name: "PK_NotaFiscalItem",
                table: "NotaFiscalItem");

            migrationBuilder.RenameTable(
                name: "NotaFiscalItem",
                newName: "NotasFiscaisItens");

            migrationBuilder.RenameIndex(
                name: "IX_NotaFiscalItem_NotaFiscalId",
                table: "NotasFiscaisItens",
                newName: "IX_NotasFiscaisItens_NotaFiscalId");

            migrationBuilder.AddPrimaryKey(
                name: "PK_NotasFiscaisItens",
                table: "NotasFiscaisItens",
                column: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_NotasFiscaisItens_NotasFiscais_NotaFiscalId",
                table: "NotasFiscaisItens",
                column: "NotaFiscalId",
                principalTable: "NotasFiscais",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_NotasFiscaisItens_NotasFiscais_NotaFiscalId",
                table: "NotasFiscaisItens");

            migrationBuilder.DropPrimaryKey(
                name: "PK_NotasFiscaisItens",
                table: "NotasFiscaisItens");

            migrationBuilder.RenameTable(
                name: "NotasFiscaisItens",
                newName: "NotaFiscalItem");

            migrationBuilder.RenameIndex(
                name: "IX_NotasFiscaisItens_NotaFiscalId",
                table: "NotaFiscalItem",
                newName: "IX_NotaFiscalItem_NotaFiscalId");

            migrationBuilder.AddPrimaryKey(
                name: "PK_NotaFiscalItem",
                table: "NotaFiscalItem",
                column: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_NotaFiscalItem_NotasFiscais_NotaFiscalId",
                table: "NotaFiscalItem",
                column: "NotaFiscalId",
                principalTable: "NotasFiscais",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
