using NERP.Modules.MasterData.Application;
using NERP.Modules.Promotion.Domain;

namespace NERP.Api.Adapters;

/// <summary>
/// Read-only adapter bridging NERP.Modules.Promotion to MasterData (Product Category/Brand/UOM &amp; Customer Classification)
/// while keeping NERP.Modules.Promotion 100% decoupled from NERP.Modules.MasterData.
/// </summary>
public sealed class PromotionMasterDataPortAdapter(IMasterDataRepository masterDataRepo) : IPromotionMasterDataPort
{
    public async Task<PromoProductContext?> ResolveProductAsync(Guid tenantId, Guid productId, Guid uomId, CancellationToken ct = default)
    {
        var prod = await masterDataRepo.GetProductByIdAsync(tenantId, productId, ct);
        if (prod is null) return null;

        var factor = 1m;
        if (uomId != prod.BaseUomId)
        {
            var convs = await masterDataRepo.ListConversionsAsync(tenantId, productId, ct);
            var direct = convs.FirstOrDefault(c => c.FromUomId == uomId && c.ToUomId == prod.BaseUomId && c.Status.Equals("Active", StringComparison.OrdinalIgnoreCase));
            if (direct is not null && direct.Factor > 0m)
                factor = direct.Factor;
            else
            {
                var inverse = convs.FirstOrDefault(c => c.FromUomId == prod.BaseUomId && c.ToUomId == uomId && c.Status.Equals("Active", StringComparison.OrdinalIgnoreCase));
                if (inverse is not null && inverse.Factor > 0m)
                    factor = decimal.Round(1m / inverse.Factor, 6, MidpointRounding.AwayFromZero);
            }
        }

        return new PromoProductContext(prod.Id, prod.CategoryId, prod.BrandId, prod.BaseUomId, factor);
    }

    public async Task<PromoCustomerContext?> ResolveCustomerAsync(Guid tenantId, Guid customerId, CancellationToken ct = default)
    {
        var cust = await masterDataRepo.GetCustomerByIdAsync(tenantId, customerId, ct);
        return cust is null ? null : new PromoCustomerContext(cust.Id, cust.CustomerTypeId, cust.CustomerGroupId, cust.CustomerChannelId);
    }
}
