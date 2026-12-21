using System.Globalization;

namespace EasyTrade.BrokerService.ExceptionHandling.Exceptions;

public class OrderLimitExceededException(decimal orderValue, decimal orderLimit)
    : Exception(
        $"Order value {orderValue.ToString("0.00", CultureInfo.InvariantCulture)} exceeds the order limit of {orderLimit.ToString("0.00", CultureInfo.InvariantCulture)}"
    )
{
    public decimal OrderValue { get; } = orderValue;
    public decimal OrderLimit { get; } = orderLimit;
}
