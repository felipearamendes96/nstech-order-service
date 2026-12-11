using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderService.Domain;
using OrderService.Domain.Products;

namespace OrderService.Infrastructure.Persistence.Configurations;

internal sealed class ProductConfiguration : IEntityTypeConfiguration<Product>
{
    public void Configure(EntityTypeBuilder<Product> builder)
    {
        builder.ToTable("products", table =>
        {
            table.HasCheckConstraint("ck_products_available_quantity", "available_quantity >= 0");
            table.HasCheckConstraint("ck_products_unit_price", "unit_price >= 0");
        });

        builder.HasKey(product => product.Id).HasName("pk_products");

        builder.Property(product => product.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(product => product.UnitPrice).HasColumnName("unit_price").HasPrecision(12, 2);
        builder.Property(product => product.Currency)
            .HasColumnName("currency")
            .HasMaxLength(3)
            .HasConversion(currency => currency.Code, code => Currency.FromCode(code));
        builder.Property(product => product.AvailableQuantity).HasColumnName("available_quantity");
    }
}
