using BTLtruc_quan.Shared.Enums;

namespace BTLtruc_quan.Shared.DTOs;

/// <summary>
/// Sản phẩm bán tại quầy POS (Thực phẩm, Đồ uống, Dụng cụ thể thao)
/// </summary>
public class CounterProductDto
{
    public int Id { get; set; }
    public int BranchId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Category { get; set; } = "Thực phẩm & Đồ uống";
    public string Unit { get; set; } = "Chai";
    public decimal Price { get; set; }
    public int StockQuantity { get; set; }
    public bool IsActive { get; set; } = true;
}

public class CreateCounterProductRequest
{
    public int BranchId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Category { get; set; } = "Thực phẩm & Đồ uống";
    public string Unit { get; set; } = "Chai";
    public decimal Price { get; set; }
    public int StockQuantity { get; set; }
}

public class UpdateCounterProductRequest
{
    public string Name { get; set; } = string.Empty;
    public string Category { get; set; } = "Thực phẩm & Đồ uống";
    public string Unit { get; set; } = "Chai";
    public decimal Price { get; set; }
    public int StockQuantity { get; set; }
    public bool IsActive { get; set; } = true;
}

public class CounterSaleItemRequest
{
    public int CounterProductId { get; set; }
    public int Quantity { get; set; }
}

/// <summary>
/// Chế độ 1: Tính trực tiếp tại quầy (Bán lẻ thực phẩm / dụng cụ, không cần gắn đơn sân)
/// </summary>
public class CounterDirectSaleRequest
{
    public int BranchId { get; set; }
    public string PerformerName { get; set; } = string.Empty;
    public string? CustomerName { get; set; }
    public string? CustomerPhone { get; set; }
    public PaymentMethod PaymentMethod { get; set; } = PaymentMethod.Cash;
    public decimal CashGiven { get; set; }
    public decimal DiscountAmount { get; set; }
    public string? Notes { get; set; }
    public List<CounterSaleItemRequest> Items { get; set; } = new();
}

/// <summary>
/// Chế độ 2: Tính theo Bill (Gộp thực phẩm / dụng cụ vào đơn đặt sân)
/// </summary>
public class AttachProductsToBookingRequest
{
    public int BookingId { get; set; }
    public string PerformerName { get; set; } = string.Empty;
    public List<CounterSaleItemRequest> Items { get; set; } = new();
}

public class BookingProductItemDto
{
    public int Id { get; set; }
    public int CounterProductId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public string Unit { get; set; } = string.Empty;
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal Amount { get; set; }
    public string? AddedByName { get; set; }
    public DateTime AddedAt { get; set; }
}
