using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartLanche.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class PortugueseToEnglishMigration : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "ValorPago",
                table: "PendingPayments",
                newName: "OriginalAmount");

            migrationBuilder.RenameColumn(
                name: "ValorOriginal",
                table: "PendingPayments",
                newName: "AmountPaid");

            migrationBuilder.RenameColumn(
                name: "StatusPagamento",
                table: "PendingPayments",
                newName: "PaymentStatus");

            migrationBuilder.RenameColumn(
                name: "DataPagamento",
                table: "PendingPayments",
                newName: "PaymentDate");

            migrationBuilder.RenameColumn(
                name: "DataHora",
                table: "PendingPayments",
                newName: "DateTime");

            migrationBuilder.RenameIndex(
                name: "IX_PendingPayments_StatusPagamento",
                table: "PendingPayments",
                newName: "IX_PendingPayments_PaymentStatus");

            migrationBuilder.RenameColumn(
                name: "ValorPago",
                table: "PendingPaymentHistory",
                newName: "AmountPaid");

            migrationBuilder.RenameColumn(
                name: "FormaPagamento",
                table: "PendingPaymentHistory",
                newName: "PaymentMethod");

            migrationBuilder.RenameColumn(
                name: "DataHora",
                table: "PendingPaymentHistory",
                newName: "DateTime");

            migrationBuilder.RenameColumn(
                name: "ValorPago",
                table: "Payments",
                newName: "Change");

            migrationBuilder.RenameColumn(
                name: "Troco",
                table: "Payments",
                newName: "AmountPaid");

            migrationBuilder.RenameColumn(
                name: "Parcelas",
                table: "Payments",
                newName: "PaymentMethod");

            migrationBuilder.RenameColumn(
                name: "FormaPagamento",
                table: "Payments",
                newName: "Installments");

            migrationBuilder.RenameColumn(
                name: "EstornoMotivo",
                table: "Payments",
                newName: "ReversalReason");

            migrationBuilder.RenameColumn(
                name: "EstornoDataHora",
                table: "Payments",
                newName: "ReversedAt");

            migrationBuilder.RenameColumn(
                name: "Estornado",
                table: "Payments",
                newName: "IsReversed");

            migrationBuilder.RenameColumn(
                name: "DataHora",
                table: "Payments",
                newName: "DateTime");

            migrationBuilder.RenameColumn(
                name: "ValorUnitario",
                table: "InventoryMovements",
                newName: "UnitPrice");

            migrationBuilder.RenameColumn(
                name: "Tipo",
                table: "InventoryMovements",
                newName: "Type");

            migrationBuilder.RenameColumn(
                name: "Quantidade",
                table: "InventoryMovements",
                newName: "Quantity");

            migrationBuilder.RenameColumn(
                name: "Motivo",
                table: "InventoryMovements",
                newName: "Reason");

            migrationBuilder.RenameColumn(
                name: "Fornecedor",
                table: "InventoryMovements",
                newName: "Supplier");

            migrationBuilder.RenameColumn(
                name: "DataHora",
                table: "InventoryMovements",
                newName: "DateTime");

            migrationBuilder.RenameIndex(
                name: "IX_InventoryMovements_Tipo",
                table: "InventoryMovements",
                newName: "IX_InventoryMovements_Type");

            migrationBuilder.RenameIndex(
                name: "IX_InventoryMovements_Motivo",
                table: "InventoryMovements",
                newName: "IX_InventoryMovements_Reason");

            migrationBuilder.RenameIndex(
                name: "IX_InventoryMovements_DataHora",
                table: "InventoryMovements",
                newName: "IX_InventoryMovements_DateTime");

            migrationBuilder.RenameColumn(
                name: "ValorUnitario",
                table: "InventoryItems",
                newName: "UnitPrice");

            migrationBuilder.RenameColumn(
                name: "UnidadeMedida",
                table: "InventoryItems",
                newName: "UnitOfMeasure");

            migrationBuilder.RenameColumn(
                name: "QuantidadeTotalRecebida",
                table: "InventoryItems",
                newName: "TotalReceivedQuantity");

            migrationBuilder.RenameColumn(
                name: "QuantidadeMinima",
                table: "InventoryItems",
                newName: "MinQuantity");

            migrationBuilder.RenameColumn(
                name: "QuantidadeAtual",
                table: "InventoryItems",
                newName: "CurrentQuantity");

            migrationBuilder.RenameColumn(
                name: "Nome",
                table: "InventoryItems",
                newName: "Name");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "PaymentStatus",
                table: "PendingPayments",
                newName: "StatusPagamento");

            migrationBuilder.RenameColumn(
                name: "PaymentDate",
                table: "PendingPayments",
                newName: "DataPagamento");

            migrationBuilder.RenameColumn(
                name: "OriginalAmount",
                table: "PendingPayments",
                newName: "ValorPago");

            migrationBuilder.RenameColumn(
                name: "DateTime",
                table: "PendingPayments",
                newName: "DataHora");

            migrationBuilder.RenameColumn(
                name: "AmountPaid",
                table: "PendingPayments",
                newName: "ValorOriginal");

            migrationBuilder.RenameIndex(
                name: "IX_PendingPayments_PaymentStatus",
                table: "PendingPayments",
                newName: "IX_PendingPayments_StatusPagamento");

            migrationBuilder.RenameColumn(
                name: "PaymentMethod",
                table: "PendingPaymentHistory",
                newName: "FormaPagamento");

            migrationBuilder.RenameColumn(
                name: "DateTime",
                table: "PendingPaymentHistory",
                newName: "DataHora");

            migrationBuilder.RenameColumn(
                name: "AmountPaid",
                table: "PendingPaymentHistory",
                newName: "ValorPago");

            migrationBuilder.RenameColumn(
                name: "ReversedAt",
                table: "Payments",
                newName: "EstornoDataHora");

            migrationBuilder.RenameColumn(
                name: "ReversalReason",
                table: "Payments",
                newName: "EstornoMotivo");

            migrationBuilder.RenameColumn(
                name: "PaymentMethod",
                table: "Payments",
                newName: "Parcelas");

            migrationBuilder.RenameColumn(
                name: "IsReversed",
                table: "Payments",
                newName: "Estornado");

            migrationBuilder.RenameColumn(
                name: "Installments",
                table: "Payments",
                newName: "FormaPagamento");

            migrationBuilder.RenameColumn(
                name: "DateTime",
                table: "Payments",
                newName: "DataHora");

            migrationBuilder.RenameColumn(
                name: "Change",
                table: "Payments",
                newName: "ValorPago");

            migrationBuilder.RenameColumn(
                name: "AmountPaid",
                table: "Payments",
                newName: "Troco");

            migrationBuilder.RenameColumn(
                name: "UnitPrice",
                table: "InventoryMovements",
                newName: "ValorUnitario");

            migrationBuilder.RenameColumn(
                name: "Type",
                table: "InventoryMovements",
                newName: "Tipo");

            migrationBuilder.RenameColumn(
                name: "Supplier",
                table: "InventoryMovements",
                newName: "Fornecedor");

            migrationBuilder.RenameColumn(
                name: "Reason",
                table: "InventoryMovements",
                newName: "Motivo");

            migrationBuilder.RenameColumn(
                name: "Quantity",
                table: "InventoryMovements",
                newName: "Quantidade");

            migrationBuilder.RenameColumn(
                name: "DateTime",
                table: "InventoryMovements",
                newName: "DataHora");

            migrationBuilder.RenameIndex(
                name: "IX_InventoryMovements_Type",
                table: "InventoryMovements",
                newName: "IX_InventoryMovements_Tipo");

            migrationBuilder.RenameIndex(
                name: "IX_InventoryMovements_Reason",
                table: "InventoryMovements",
                newName: "IX_InventoryMovements_Motivo");

            migrationBuilder.RenameIndex(
                name: "IX_InventoryMovements_DateTime",
                table: "InventoryMovements",
                newName: "IX_InventoryMovements_DataHora");

            migrationBuilder.RenameColumn(
                name: "UnitPrice",
                table: "InventoryItems",
                newName: "ValorUnitario");

            migrationBuilder.RenameColumn(
                name: "UnitOfMeasure",
                table: "InventoryItems",
                newName: "UnidadeMedida");

            migrationBuilder.RenameColumn(
                name: "TotalReceivedQuantity",
                table: "InventoryItems",
                newName: "QuantidadeTotalRecebida");

            migrationBuilder.RenameColumn(
                name: "Name",
                table: "InventoryItems",
                newName: "Nome");

            migrationBuilder.RenameColumn(
                name: "MinQuantity",
                table: "InventoryItems",
                newName: "QuantidadeMinima");

            migrationBuilder.RenameColumn(
                name: "CurrentQuantity",
                table: "InventoryItems",
                newName: "QuantidadeAtual");
        }
    }
}
