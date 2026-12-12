using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BTLtruc_quan.WebApi.Migrations
{
    /// <inheritdoc />
    public partial class AddCounterProductsAndInvoiceSupplements : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_users_branch_role",
                table: "users");

            migrationBuilder.DropIndex(
                name: "ix_invoices_booking_id",
                table: "invoices");

            migrationBuilder.DropCheckConstraint(
                name: "CK_bookings_status",
                table: "bookings");

            migrationBuilder.AlterColumn<long>(
                name: "booking_id",
                table: "invoices",
                type: "bigint",
                nullable: true,
                oldClrType: typeof(long),
                oldType: "bigint");

            migrationBuilder.AddColumn<long>(
                name: "branch_id",
                table: "invoices",
                type: "bigint",
                nullable: false,
                defaultValue: 1L);

            migrationBuilder.AddColumn<decimal>(
                name: "court_fee",
                table: "invoices",
                type: "decimal(12,0)",
                precision: 12,
                scale: 0,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "customer_name",
                table: "invoices",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "customer_phone",
                table: "invoices",
                type: "varchar(20)",
                unicode: false,
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "discount_amount",
                table: "invoices",
                type: "decimal(12,0)",
                precision: 12,
                scale: 0,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "payment_method",
                table: "invoices",
                type: "varchar(30)",
                unicode: false,
                maxLength: 30,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "sale_mode",
                table: "invoices",
                type: "varchar(30)",
                unicode: false,
                maxLength: 30,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<decimal>(
                name: "supplement_amount",
                table: "invoices",
                type: "decimal(12,0)",
                precision: 12,
                scale: 0,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "supplement_summary",
                table: "invoices",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "counter_product_id",
                table: "invoice_items",
                type: "bigint",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "counter_products",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    branch_id = table.Column<long>(type: "bigint", nullable: false),
                    code = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    category = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    unit = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    price = table.Column<decimal>(type: "decimal(12,0)", precision: 12, scale: 0, nullable: false),
                    stock_qty = table.Column<int>(type: "int", nullable: false),
                    is_active = table.Column<bool>(type: "bit", nullable: false),
                    deleted_at = table.Column<DateTime>(type: "datetime2(0)", nullable: true),
                    created_at = table.Column<DateTime>(type: "datetime2(0)", nullable: false),
                    updated_at = table.Column<DateTime>(type: "datetime2(0)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_counter_products", x => x.id);
                    table.CheckConstraint("CK_counter_products_price", "[price] >= 0");
                    table.CheckConstraint("CK_counter_products_stock", "[stock_qty] >= 0");
                    table.ForeignKey(
                        name: "fk_counter_products_branches_branch_id",
                        column: x => x.branch_id,
                        principalTable: "branches",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "booking_products",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    booking_id = table.Column<long>(type: "bigint", nullable: false),
                    counter_product_id = table.Column<long>(type: "bigint", nullable: false),
                    name_snapshot = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    category_snapshot = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    unit_snapshot = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    quantity = table.Column<int>(type: "int", nullable: false),
                    unit_price_snapshot = table.Column<decimal>(type: "decimal(12,0)", precision: 12, scale: 0, nullable: false),
                    amount = table.Column<decimal>(type: "decimal(12,0)", precision: 12, scale: 0, nullable: false),
                    added_by_name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    added_at = table.Column<DateTime>(type: "datetime2(0)", nullable: false),
                    created_at = table.Column<DateTime>(type: "datetime2(0)", nullable: false),
                    updated_at = table.Column<DateTime>(type: "datetime2(0)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_booking_products", x => x.id);
                    table.CheckConstraint("CK_booking_products_qty", "[quantity] > 0 AND [unit_price_snapshot] >= 0");
                    table.ForeignKey(
                        name: "fk_booking_products_bookings_booking_id",
                        column: x => x.booking_id,
                        principalTable: "bookings",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_booking_products_counter_products_counter_product_id",
                        column: x => x.counter_product_id,
                        principalTable: "counter_products",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_users_branch_role",
                table: "users",
                sql: "([role_id] IN (2, 3) AND [branch_id] IS NOT NULL) OR ([role_id] NOT IN (2, 3) AND [branch_id] IS NULL)");

            migrationBuilder.CreateIndex(
                name: "ix_invoices_booking_id",
                table: "invoices",
                column: "booking_id",
                unique: true,
                filter: "[booking_id] IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "CK_invoices_supplement",
                table: "invoices",
                sql: "[supplement_amount] >= 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_bookings_status",
                table: "bookings",
                sql: "[status] IN ('Holding','PendingPayment','Deposited','Confirmed','CheckedIn','Completed','Cancelled','Expired','NoShow')");

            migrationBuilder.CreateIndex(
                name: "ix_booking_products_booking_id",
                table: "booking_products",
                column: "booking_id");

            migrationBuilder.CreateIndex(
                name: "ix_booking_products_counter_product_id",
                table: "booking_products",
                column: "counter_product_id");

            migrationBuilder.CreateIndex(
                name: "ix_counter_products_branch_id_code",
                table: "counter_products",
                columns: new[] { "branch_id", "code" },
                unique: true,
                filter: "[deleted_at] IS NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "booking_products");

            migrationBuilder.DropTable(
                name: "counter_products");

            migrationBuilder.DropCheckConstraint(
                name: "CK_users_branch_role",
                table: "users");

            migrationBuilder.DropIndex(
                name: "ix_invoices_booking_id",
                table: "invoices");

            migrationBuilder.DropCheckConstraint(
                name: "CK_invoices_supplement",
                table: "invoices");

            migrationBuilder.DropCheckConstraint(
                name: "CK_bookings_status",
                table: "bookings");

            migrationBuilder.DropColumn(
                name: "branch_id",
                table: "invoices");

            migrationBuilder.DropColumn(
                name: "court_fee",
                table: "invoices");

            migrationBuilder.DropColumn(
                name: "customer_name",
                table: "invoices");

            migrationBuilder.DropColumn(
                name: "customer_phone",
                table: "invoices");

            migrationBuilder.DropColumn(
                name: "discount_amount",
                table: "invoices");

            migrationBuilder.DropColumn(
                name: "payment_method",
                table: "invoices");

            migrationBuilder.DropColumn(
                name: "sale_mode",
                table: "invoices");

            migrationBuilder.DropColumn(
                name: "supplement_amount",
                table: "invoices");

            migrationBuilder.DropColumn(
                name: "supplement_summary",
                table: "invoices");

            migrationBuilder.DropColumn(
                name: "counter_product_id",
                table: "invoice_items");

            migrationBuilder.AlterColumn<long>(
                name: "booking_id",
                table: "invoices",
                type: "bigint",
                nullable: false,
                defaultValue: 0L,
                oldClrType: typeof(long),
                oldType: "bigint",
                oldNullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_users_branch_role",
                table: "users",
                sql: "([role_id] = 2 AND [branch_id] IS NOT NULL) OR ([role_id] <> 2 AND [branch_id] IS NULL)");

            migrationBuilder.CreateIndex(
                name: "ix_invoices_booking_id",
                table: "invoices",
                column: "booking_id",
                unique: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_bookings_status",
                table: "bookings",
                sql: "[status] IN ('Holding','Deposited','CheckedIn','Completed','Cancelled','Expired','NoShow')");
        }
    }
}
