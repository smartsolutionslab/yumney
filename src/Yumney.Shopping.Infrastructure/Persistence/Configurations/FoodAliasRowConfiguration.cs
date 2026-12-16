using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartSolutionsLab.Yumney.Shared.Quantities;
using SmartSolutionsLab.Yumney.Shared.Quantities.Foods;
using SmartSolutionsLab.Yumney.Shopping.Infrastructure.Persistence.Foods;

namespace SmartSolutionsLab.Yumney.Shopping.Infrastructure.Persistence.Configurations;

internal sealed class FoodAliasRowConfiguration : IEntityTypeConfiguration<FoodAliasRow>
{
	public void Configure(EntityTypeBuilder<FoodAliasRow> builder)
	{
		builder.ToTable("FoodAliases");
		builder.HasKey(alias => alias.Alias);
		builder.Property(alias => alias.Alias).HasMaxLength(FoodKey.MaxLength);
		builder.Property(alias => alias.FoodKey).HasMaxLength(FoodKey.MaxLength).IsRequired();
		builder.Property(alias => alias.GermanName).HasMaxLength(FoodName.MaxLength).IsRequired();
		builder.Property(alias => alias.EnglishName).HasMaxLength(FoodName.MaxLength).IsRequired();
		builder.Property(alias => alias.Category).HasMaxLength(IngredientCategory.MaxLength);
		builder.Property(alias => alias.LearnedAt).IsRequired();

		builder.HasIndex(alias => alias.FoodKey);
	}
}
