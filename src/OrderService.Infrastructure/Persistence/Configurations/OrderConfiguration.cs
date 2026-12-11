using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderService.Domain;
using OrderService.Domain.Orders;

namespace OrderService.Infrastructure.Persistence.Configurations;

internal sealed class OrderConfiguration : IEntityTypeConfiguration<Order>
{
    public void Configure(EntityTypeBuilder<Order> builder)
    {
        builder.ToTable("orders");

        builder.HasKey(order => order.Id).HasName("pk_orders");

        builder.Property(order => order.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(order => order.CustomerId).HasColumnName("customer_id");
        builder.Property(order => order.Status).HasColumnName("status").HasMaxLength(20).HasConversion<string>();
        builder.Property(order => order.Currency)
            .HasColumnName("currency")
            .HasMaxLength(3)
            .HasConversion(currency => currency.Code, code => Currency.FromCode(code));
        builder.Property(order => order.Total).HasColumnName("total").HasPrecision(28, 2);
        builder.Property(order => order.CreatedAt).HasColumnName("created_at");

        // HasMany, e não OwnsMany: o tipo possuído seria carregado junto e mudaria o SQL do bloqueio.
        builder.HasMany(order => order.Items)
            .WithOne()
            .HasForeignKey(OrderItemConfiguration.OrderId)
            .HasConstraintName("fk_order_items_orders")
            .OnDelete(DeleteBehavior.Cascade);

        // Crescentes: o Postgres os lê de trás para frente para trazer os mais recentes primeiro.
        builder.HasIndex(order => new { order.CreatedAt, order.Id })
            .HasDatabaseName("ix_orders_created_at_id");
        builder.HasIndex(order => new { order.CustomerId, order.CreatedAt, order.Id })
            .HasDatabaseName("ix_orders_customer_id_created_at_id");
        builder.HasIndex(order => new { order.Status, order.CreatedAt, order.Id })
            .HasDatabaseName("ix_orders_status_created_at_id");
    }
}
