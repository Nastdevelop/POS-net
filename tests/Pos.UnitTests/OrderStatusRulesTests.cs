using Pos.Application.Common;
using Pos.Domain.Enums;
using Pos.Domain.Rules;

namespace Pos.UnitTests;

public class OrderStatusRulesTests
{
    [Theory]
    [InlineData(OrderStatus.Pending, OrderStatus.Cancelled, true)]
    [InlineData(OrderStatus.Cooking, OrderStatus.Ready, true)]
    [InlineData(OrderStatus.Cooking, OrderStatus.Cancelled, true)]
    [InlineData(OrderStatus.Ready, OrderStatus.Completed, true)]
    [InlineData(OrderStatus.Pending, OrderStatus.Cooking, false)]
    [InlineData(OrderStatus.Completed, OrderStatus.Cooking, false)]
    [InlineData(OrderStatus.Cancelled, OrderStatus.Cooking, false)]
    public void CanTransition_EnforcesAllowedStatusFlow(OrderStatus from, OrderStatus to, bool expected)
    {
        Assert.Equal(expected, OrderStatusRules.CanTransition(from, to));
    }

    [Fact]
    public void Cooking_RequiresPaidPayment()
    {
        Assert.True(OrderStatusRules.RequiresPaidPayment(OrderStatus.Cooking));
        Assert.False(OrderStatusRules.RequiresPaidPayment(OrderStatus.Ready));
    }

    [Fact]
    public void CashierTransition_OnlyCoversCookingToReadyAndReadyToCompleted()
    {
        Assert.True(OrderStatusRules.IsCashierTransition(OrderStatus.Cooking, OrderStatus.Ready));
        Assert.True(OrderStatusRules.IsCashierTransition(OrderStatus.Ready, OrderStatus.Completed));
        Assert.False(OrderStatusRules.IsCashierTransition(OrderStatus.Pending, OrderStatus.Cooking));
    }
}

public class SecureTokensTests
{
    [Fact]
    public void Hash_IsStable_AndMatches()
    {
        var token = SecureTokens.NewToken();
        var hash = SecureTokens.Hash(token);

        Assert.Equal(hash, SecureTokens.Hash(token));
        Assert.True(SecureTokens.Matches(token, hash));
        Assert.False(SecureTokens.Matches(token + "x", hash));
    }

    [Fact]
    public void NewToken_IsUrlSafe_AndUnique()
    {
        var first = SecureTokens.NewToken();
        var second = SecureTokens.NewToken();

        Assert.NotEqual(first, second);
        Assert.DoesNotContain('+', first);
        Assert.DoesNotContain('/', first);
        Assert.DoesNotContain('=', first);
    }
}

public class DocumentNumbersTests
{
    [Fact]
    public void OrderAndReceiptNumbers_HaveExpectedPrefix()
    {
        Assert.StartsWith("ORD-", DocumentNumbers.NewOrderNumber());
        Assert.StartsWith("RCPT-", DocumentNumbers.NewReceiptNumber());
    }
}
