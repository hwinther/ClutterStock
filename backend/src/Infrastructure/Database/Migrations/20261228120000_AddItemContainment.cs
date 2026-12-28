using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ClutterStock.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddItemContainment : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<int>(
                name: "RoomId",
                table: "Item",
                type: "integer",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "integer");

            migrationBuilder.AddColumn<string>(
                name: "Attributes",
                table: "Item",
                type: "jsonb",
                nullable: false,
                defaultValueSql: "'{}'::jsonb");

            migrationBuilder.AddColumn<int>(
                name: "ParentItemId",
                table: "Item",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Quantity",
                table: "Item",
                type: "integer",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<string>(
                name: "Status",
                table: "Item",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "InUse");

            migrationBuilder.CreateIndex(
                name: "IX_Item_ParentItemId",
                table: "Item",
                column: "ParentItemId");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Item_NotInsideItself",
                table: "Item",
                sql: "\"ParentItemId\" <> \"Id\"");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Item_Placement",
                table: "Item",
                sql: "num_nonnulls(\"RoomId\", \"ParentItemId\") = 1");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Item_Quantity",
                table: "Item",
                sql: "\"Quantity\" > 0");

            migrationBuilder.AddForeignKey(
                name: "FK_Item_Item_ParentItemId",
                table: "Item",
                column: "ParentItemId",
                principalTable: "Item",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Item_Item_ParentItemId",
                table: "Item");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Item_NotInsideItself",
                table: "Item");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Item_Placement",
                table: "Item");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Item_Quantity",
                table: "Item");

            // The old schema has no nesting: put every nested item directly in the room it is effectively in.
            migrationBuilder.Sql(
                """
                WITH RECURSIVE placed AS (
                    SELECT "Id", "RoomId" FROM "Item" WHERE "RoomId" IS NOT NULL
                    UNION ALL
                    SELECT nested."Id", placed."RoomId" FROM "Item" AS nested JOIN placed ON nested."ParentItemId" = placed."Id"
                )
                UPDATE "Item" SET "RoomId" = placed."RoomId"
                FROM placed
                WHERE "Item"."Id" = placed."Id" AND "Item"."RoomId" IS NULL;
                """);

            migrationBuilder.DropIndex(
                name: "IX_Item_ParentItemId",
                table: "Item");

            migrationBuilder.DropColumn(
                name: "Attributes",
                table: "Item");

            migrationBuilder.DropColumn(
                name: "ParentItemId",
                table: "Item");

            migrationBuilder.DropColumn(
                name: "Quantity",
                table: "Item");

            migrationBuilder.DropColumn(
                name: "Status",
                table: "Item");

            migrationBuilder.AlterColumn<int>(
                name: "RoomId",
                table: "Item",
                type: "integer",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "integer",
                oldNullable: true);
        }
    }
}
