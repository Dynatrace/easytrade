using EasyTrade.BrokerService.ExceptionHandling;
using EasyTrade.BrokerService.ExceptionHandling.Exceptions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Logging.Abstractions;

namespace EasyTrade.BrokerService.Test.UnitTests;

public class BrokerExceptionFilterTests
{
    [Fact]
    public void OnException_OrderLimitExceeded_Returns400WithOrderValueAndLimit()
    {
        var context = ExceptionContextFor(new OrderLimitExceededException(4200M, 100M));

        new BrokerExceptionFilter(NullLogger<BrokerExceptionFilter>.Instance).OnException(context);

        var result = Assert.IsType<ObjectResult>(context.Result);
        var body = Assert.IsType<OrderLimitErrorResponse>(result.Value);
        Assert.Equal(
            (400, 400, 4200M, 100M, "Order value 4200.00 exceeds the order limit of 100.00"),
            (result.StatusCode, body.StatusCode, body.OrderValue, body.OrderLimit, body.Message)
        );
    }

    [Fact]
    public void OnException_NotEnoughMoney_ReturnsPlainErrorResponse()
    {
        var context = ExceptionContextFor(new NotEnoughMoneyException());

        new BrokerExceptionFilter(NullLogger<BrokerExceptionFilter>.Instance).OnException(context);

        var result = Assert.IsType<ObjectResult>(context.Result);
        Assert.Equal(typeof(ErrorResponse), result.Value!.GetType());
    }

    private static ExceptionContext ExceptionContextFor(Exception exception) =>
        new(
            new ActionContext(new DefaultHttpContext(), new RouteData(), new ActionDescriptor()),
            []
        )
        {
            Exception = exception,
        };
}
