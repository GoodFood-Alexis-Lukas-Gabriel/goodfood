using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrderService.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddOrderAddresses : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "delivery_address_city",
                table: "orders",
                type: "character varying(100)",
                maxLength: 100,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "delivery_address_country",
                table: "orders",
                type: "character(2)",
                fixedLength: true,
                maxLength: 2,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "delivery_address_instructions",
                table: "orders",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "delivery_address_postal_code",
                table: "orders",
                type: "character varying(10)",
                maxLength: 10,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "delivery_address_street",
                table: "orders",
                type: "character varying(200)",
                maxLength: 200,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "pickup_address_city",
                table: "orders",
                type: "character varying(100)",
                maxLength: 100,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "pickup_address_country",
                table: "orders",
                type: "character(2)",
                fixedLength: true,
                maxLength: 2,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "pickup_address_instructions",
                table: "orders",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "pickup_address_postal_code",
                table: "orders",
                type: "character varying(10)",
                maxLength: 10,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "pickup_address_street",
                table: "orders",
                type: "character varying(200)",
                maxLength: 200,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "restaurant_name",
                table: "orders",
                type: "character varying(120)",
                maxLength: 120,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddCheckConstraint(
                name: "ck_orders_delivery_address_country",
                table: "orders",
                sql: "delivery_address_country IN ('BE', 'FR', 'LU')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_orders_delivery_address_country",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "delivery_address_city",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "delivery_address_country",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "delivery_address_instructions",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "delivery_address_postal_code",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "delivery_address_street",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "pickup_address_city",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "pickup_address_country",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "pickup_address_instructions",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "pickup_address_postal_code",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "pickup_address_street",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "restaurant_name",
                table: "orders");
        }
    }
}
