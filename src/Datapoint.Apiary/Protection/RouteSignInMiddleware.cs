namespace Datapoint.Apiary.Protection;

public sealed class RouteSignInMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context, RouteSignIn signIn)
    {
        if (!RouteSignIn.Handles(context.Request.Path) || !(HttpMethods.IsGet(context.Request.Method) || HttpMethods.IsHead(context.Request.Method)))
        {
            await next(context);
            return;
        }

        var result = await signIn.HandleAsync(context);
        await result.ExecuteAsync(context);
    }
}
