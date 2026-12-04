using UniversalPOS.Application.Common;

namespace UniversalPOS.Application.Security;

public static class AccessRoles
{
    public const string Owner = "Owner";
    public const string Sales = "Sales";
    public const string Inventory = "Inventory";
    public const string Finance = "Finance";

    public static readonly IReadOnlyList<RoleDefinition> All =
    [
        new(Owner, "Full access, including staff and business settings", Permissions.All.Select(permission => permission.Code).ToArray()),
        new(Sales, "Sell, refund, and run the register",
        [
            Permissions.ProductView,
            Permissions.SaleCreate,
            Permissions.SaleRefund,
            Permissions.DiscountApply,
            Permissions.ShiftManage
        ]),
        new(Inventory, "Maintain products and stock",
        [
            Permissions.ProductView,
            Permissions.ProductCreate,
            Permissions.ProductEdit,
            Permissions.StockAdjust
        ]),
        new(Finance, "Reports, the cash drawer, and refunds",
        [
            Permissions.ReportView,
            Permissions.SaleRefund,
            Permissions.ShiftManage
        ])
    ];

    public static RoleDefinition Require(string? name)
    {
        var match = All.FirstOrDefault(role => role.Name.Equals(name?.Trim(), StringComparison.OrdinalIgnoreCase));
        if (match is null)
            throw new AppException("INVALID_ROLE", "Choose Owner, Sales, Inventory, or Finance.");
        return match;
    }
}

public sealed record RoleDefinition(string Name, string Description, IReadOnlyList<string> Permissions);
