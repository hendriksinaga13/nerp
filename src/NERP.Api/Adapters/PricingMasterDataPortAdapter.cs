using NERP.Modules.MasterData.Application;
using NERP.Modules.MasterData.Domain;
using NERP.Modules.Pricing.Domain;

namespace NERP.Api.Adapters;

/// <summary>
/// Read-only adapter bridging NERP.Modules.Pricing to MasterData (Product UOM conversions & Customer scope)
/// while keeping NERP.Modules.Pricing 100% decoupled from NERP.Modules.MasterData.
/// </summary>
public sealed class PricingMasterDataPortAdapter(
    IMasterDataRepository masterDataRepo,
    IProductMdmRepository productMdmRepo) : IPricingMasterDataPort
{
    public async Task<PricingProductSnapshot?> ResolveProductAndUomAsync(Guid tenantId, Guid productId, Guid requestedUomId, CancellationToken ct = default)
    {
        var prod = await masterDataRepo.GetProductByIdAsync(tenantId, productId, ct);
        if (prod is null) return null;

        var isSellable = prod.IsActive && prod.Status == ProductStatus.Active;
        if (requestedUomId == prod.BaseUomId)
            return new PricingProductSnapshot(prod.Id, prod.BaseUomId, isSellable, 1m);

        var prodUoms = await productMdmRepo.ListProductUomsAsync(tenantId, productId, ct);
        var uomAllowed = prodUoms.Count == 0 || prodUoms.Any(u => u.UomId == requestedUomId && u.IsActive && u.IsSalesUom);
        if (!uomAllowed) return null;

        var convs = await masterDataRepo.ListConversionsAsync(tenantId, productId, ct);
        var direct = convs.FirstOrDefault(c => c.FromUomId == requestedUomId && c.ToUomId == prod.BaseUomId && c.Status.Equals("Active", StringComparison.OrdinalIgnoreCase));
        if (direct is not null && direct.Factor > 0m)
            return new PricingProductSnapshot(prod.Id, prod.BaseUomId, isSellable, direct.Factor);

        var inverse = convs.FirstOrDefault(c => c.FromUomId == prod.BaseUomId && c.ToUomId == requestedUomId && c.Status.Equals("Active", StringComparison.OrdinalIgnoreCase));
        if (inverse is not null && inverse.Factor > 0m)
            return new PricingProductSnapshot(prod.Id, prod.BaseUomId, isSellable, decimal.Round(1m / inverse.Factor, 6, MidpointRounding.AwayFromZero));

        return null;
    }

    public async Task<PricingCustomerSnapshot?> ResolveCustomerContextAsync(Guid tenantId, Guid customerId, CancellationToken ct = default)
    {
        var cust = await masterDataRepo.GetCustomerByIdAsync(tenantId, customerId, ct);
        return cust is null ? null : new PricingCustomerSnapshot(cust.Id, cust.CustomerGroupId, cust.CustomerChannelId);
    }
}
