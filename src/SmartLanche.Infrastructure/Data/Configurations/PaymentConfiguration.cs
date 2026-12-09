using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartLanche.Domain.Entities;
using SmartLanche.Domain.Enums;

namespace SmartLanche.Infrastructure.Data.Configurations;

public class PaymentConfiguration : IEntityTypeConfiguration<Payment>
{
    public void Configure(EntityTypeBuilder<Payment> builder)
    {
        builder.ToTable("Payments");

        builder.HasKey(payment => payment.Id);

        builder.Property(payment => payment.PaymentMethod)
            .IsRequired()
            .HasConversion<int>();

        builder.Property(payment => payment.AmountPaid)
            .IsRequired()
            .HasColumnType("decimal(18,2)")
            .HasPrecision(18, 2);

        builder.Property(payment => payment.Change)
            .IsRequired()
            .HasColumnType("decimal(18,2)")
            .HasPrecision(18, 2);

        builder.Property(payment => payment.Installments)
            .IsRequired();

        builder.Property(payment => payment.DateTime)
            .IsRequired();

        builder.Property(payment => payment.Notes)
            .HasMaxLength(500);

        builder.Property(payment => payment.IsReversed)
            .IsRequired();

        builder.Property(payment => payment.ReversedAt)
            .IsRequired(false);

        builder.Property(payment => payment.ReversalReason)
            .HasMaxLength(500);

        builder.HasOne(payment => payment.Order)
            .WithMany(order => order.Payments)
            .HasForeignKey(payment => payment.OrderId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}