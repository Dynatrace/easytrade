namespace EasyTrade.BrokerService.ExceptionHandling;

/// <summary>
/// Error body of a rejected order. Carries the order value and the limit so a business
/// event built from the response can tell how much a rejection cost.
/// </summary>
public class OrderLimitErrorResponse(
    int statusCode,
    string message,
    decimal orderValue,
    decimal orderLimit
) : ErrorResponse(statusCode, message)
{
    public decimal OrderValue { get; set; } = orderValue;
    public decimal OrderLimit { get; set; } = orderLimit;
}
