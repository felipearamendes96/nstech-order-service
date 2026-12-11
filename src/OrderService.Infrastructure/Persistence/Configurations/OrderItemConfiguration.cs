using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderService.Domain.Orders;
using OrderService.Domain.Products;

namespace OrderService.Infrastructure.Persistence.Configurations;

internal sealed class OrderItemConfiguration : IEntityTypeConfiguration<OrderItem>
{
    /// <summary>Propriedade interna do EF: o item não precisa conhecer o próprio pedido.</summary>
    public const string OrderId = "OrderId";

    public void Configure(EntityTypeBuilder<OrderItem> builder)
    {
        builder.ToTable("order_items", table =>
            table.HasCheckConstraint("ck_order_items_quantity", "quantity > 0"));

        builder.Property<Guid>(OrderId).HasColumnName("order_id");
        builder.Property(item => item.ProductId).HasColumnName("product_id");
        builder.Property(item => item.UnitPrice).HasColumnName("unit_price").HasPrecision(12, 2);
        builder.Property(item => item.Quantity).HasColumnName("quantity");

        builder.HasKey(OrderId, nameof(OrderItem.ProductId)).HasName("pk_order_items");

        builder.HasOne<Product>()
            .WithMany()
            .HasForeignKey(item => item.ProductId)
            .HasConstraintName("fk_order_items_products")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(item => item.ProductId).HasDatabaseName("ix_order_items_product_id");
    }
}
