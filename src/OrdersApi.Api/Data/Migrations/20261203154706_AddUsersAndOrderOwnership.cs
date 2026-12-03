using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrdersApi.Api.Data.Migrations;

/// <inheritdoc />
public partial class _20261203154706_AddUsersAndOrderOwnership : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_orders_CreatedAt",
            table: "orders");

        migrationBuilder.DropColumn(
            name: "CustomerEmail",
            table: "orders");

        migrationBuilder.AddColumn<Guid>(
            name: "CustomerId",
            table: "orders",
            type: "uuid",
            nullable: false,
            defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

        migrationBuilder.CreateTable(
            name: "users",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Email = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: false),
                PasswordHash = table.Column<string>(type: "text", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_users", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_orders_CustomerId_CreatedAt",
            table: "orders",
            columns: new[] { "CustomerId", "CreatedAt" });

        migrationBuilder.CreateIndex(
            name: "IX_users_Email",
            table: "users",
            column: "Email",
            unique: true);

        migrationBuilder.AddForeignKey(
            name: "FK_orders_users_CustomerId",
            table: "orders",
            column: "CustomerId",
            principalTable: "users",
            principalColumn: "Id",
            onDelete: ReferentialAction.Cascade);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_orders_users_CustomerId",
            table: "orders");

        migrationBuilder.DropTable(
            name: "users");

        migrationBuilder.DropIndex(
            name: "IX_orders_CustomerId_CreatedAt",
            table: "orders");

        migrationBuilder.DropColumn(
            name: "CustomerId",
            table: "orders");

        migrationBuilder.AddColumn<string>(
            name: "CustomerEmail",
            table: "orders",
            type: "character varying(254)",
            maxLength: 254,
            nullable: false,
            defaultValue: "");

        migrationBuilder.CreateIndex(
            name: "IX_orders_CreatedAt",
            table: "orders",
            column: "CreatedAt");
    }
}
