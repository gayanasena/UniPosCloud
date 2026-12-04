namespace UniversalPOS.Application.Security;

public static class Permissions
{
    public const string ProductView = "PRODUCT_VIEW";
    public const string ProductCreate = "PRODUCT_CREATE";
    public const string ProductEdit = "PRODUCT_EDIT";
    public const string SaleCreate = "SALE_CREATE";
    public const string SaleRefund = "SALE_REFUND";
    public const string DiscountApply = "DISCOUNT_APPLY";
    public const string StockAdjust = "STOCK_ADJUST";
    public const string ReportView = "REPORT_FINANCIAL_VIEW";
    public const string BusinessSettings = "BUSINESS_SETTINGS_MANAGE";
    public const string ShiftManage = "SHIFT_MANAGE";
    public const string UserManage = "USER_MANAGE";

    public static readonly IReadOnlyList<PermissionDefinition> All =
    [
        new(ProductView, "View products", "Catalog"),
        new(ProductCreate, "Create products", "Catalog"),
        new(ProductEdit, "Edit products", "Catalog"),
        new(SaleCreate, "Create sales", "Sales"),
        new(SaleRefund, "Process refunds", "Sales"),
        new(DiscountApply, "Apply discounts", "Sales"),
        new(StockAdjust, "Adjust stock", "Inventory"),
        new(ReportView, "View financial reports", "Reporting"),
        new(BusinessSettings, "Configure business settings", "Business"),
        new(ShiftManage, "Open and close registers", "Finance"),
        new(UserManage, "Manage staff access", "Business")
    ];
}

public sealed record PermissionDefinition(string Code, string Name, string Module);
