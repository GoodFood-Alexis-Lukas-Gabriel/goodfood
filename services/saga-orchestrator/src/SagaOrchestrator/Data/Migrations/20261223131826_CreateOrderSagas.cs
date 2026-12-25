using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SagaOrchestrator.Data.Migrations
{
    /// <inheritdoc />
    public partial class CreateOrderSagas : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "order_sagas",
                columns: table => new
                {
                    order_id = table.Column<Guid>(type: "uuid", nullable: false),
                    correlation_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    customer_id = table.Column<string>(type: "text", nullable: false),
                    restaurant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    amount = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: false),
                    currency = table.Column<string>(type: "character(3)", fixedLength: true, maxLength: 3, nullable: false),
                    state = table.Column<string>(type: "character varying(19)", maxLength: 19, nullable: false),
                    attempt = table.Column<int>(type: "integer", nullable: false),
                    pending_command_id = table.Column<Guid>(type: "uuid", nullable: true),
                    deadline = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    payment_id = table.Column<Guid>(type: "uuid", nullable: true),
                    delivery_id = table.Column<Guid>(type: "uuid", nullable: true),
                    failure_reason = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    failure_detail = table.Column<string>(type: "text", nullable: true),
                    started_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    delivery = table.Column<string>(type: "jsonb", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_order_sagas", x => x.order_id);
                    table.CheckConstraint("ck_order_sagas_amount_positive", "amount > 0");
                    table.CheckConstraint("ck_order_sagas_attempt_not_negative", "attempt >= 0");
                    table.CheckConstraint("ck_order_sagas_state_known", "state IN ('PAYMENT_PENDING', 'DELIVERY_PENDING', 'IN_DELIVERY', 'COMPLETED', 'CANCELLED', 'MANUAL_INTERVENTION')");
                });

            migrationBuilder.CreateIndex(
                name: "ix_order_sagas_deadline",
                table: "order_sagas",
                column: "deadline",
                filter: "deadline IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "order_sagas");
        }
    }
}
