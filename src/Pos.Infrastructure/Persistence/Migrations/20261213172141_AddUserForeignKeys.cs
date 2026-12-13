using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Pos.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddUserForeignKeys : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_orders_CreatedByUserId",
                table: "orders",
                column: "CreatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_order_status_histories_ChangedByUserId",
                table: "order_status_histories",
                column: "ChangedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_audit_logs_ActorUserId",
                table: "audit_logs",
                column: "ActorUserId");

            migrationBuilder.AddForeignKey(
                name: "FK_audit_logs_users_ActorUserId",
                table: "audit_logs",
                column: "ActorUserId",
                principalTable: "users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_order_status_histories_users_ChangedByUserId",
                table: "order_status_histories",
                column: "ChangedByUserId",
                principalTable: "users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_orders_users_CreatedByUserId",
                table: "orders",
                column: "CreatedByUserId",
                principalTable: "users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_audit_logs_users_ActorUserId",
                table: "audit_logs");

            migrationBuilder.DropForeignKey(
                name: "FK_order_status_histories_users_ChangedByUserId",
                table: "order_status_histories");

            migrationBuilder.DropForeignKey(
                name: "FK_orders_users_CreatedByUserId",
                table: "orders");

            migrationBuilder.DropIndex(
                name: "IX_orders_CreatedByUserId",
                table: "orders");

            migrationBuilder.DropIndex(
                name: "IX_order_status_histories_ChangedByUserId",
                table: "order_status_histories");

            migrationBuilder.DropIndex(
                name: "IX_audit_logs_ActorUserId",
                table: "audit_logs");
        }
    }
}
