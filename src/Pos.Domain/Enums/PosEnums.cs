namespace Pos.Domain.Enums;

public enum UserRole
{
    Manager = 0,
    Cashier = 1,
}

public enum OrderType
{
    DineIn = 0,
    Takeaway = 1,
}

public enum OrderSource
{
    QrCustomer = 0,
    CashierManual = 1,
}

public enum OrderStatus
{
    Pending = 0,
    Cooking = 1,
    Ready = 2,
    Completed = 3,
    Cancelled = 4,
}

public enum PaymentMethod
{
    Cash = 0,
    PaymentGateway = 1,
}

public enum PaymentStatus
{
    Pending = 0,
    Paid = 1,
    Failed = 2,
    Expired = 3,
    Refunded = 4,
}

public enum CashTransactionType
{
    Income = 0,
    Expense = 1,
}

public enum WebhookProcessingStatus
{
    Received = 0,
    Processed = 1,
    Failed = 2,
    Ignored = 3,
}
