using Datapoint.Apiary.Api;
using Datapoint.Apiary.Cluster.Protection;
using Datapoint.Apiary.Cluster.Raft;
using Datapoint.Apiary.Cluster.Recovery;
using Datapoint.Apiary.Management.Accounts;
using Datapoint.Apiary.Proxy.Protection;

namespace Datapoint.Apiary.Recovery;

public static class OperatorEndpoints
{
    public static RouteGroupBuilder MapApiaryOperator(this RouteGroupBuilder group)
    {
        var recovery = group.MapGroup("/recovery").AddEndpointFilter(RequireLocalOperatorAsync);
        recovery.MapPost("/plan", async (RaftClusterState cluster, CancellationToken ct) =>
            Results.Json(await cluster.PlanRecoveryAsync(ct), ApiJson.Options));
        recovery.MapPost("/start", async (RaftClusterState cluster, CancellationToken ct) =>
        {
            try
            {
                await cluster.RequestRecoveryAsync(node: null, requestedBy: null, address: null, ct);
                return Results.Accepted();
            }
            catch (RecoveryRefusedException refused)
            {
                return new ApiProblem(StatusCodes.Status409Conflict, refused.Code).ToResult();
            }
        });
        var protection = group.MapGroup("/protection").AddEndpointFilter(RequireLocalOperatorAsync);
        protection.MapPost("/under-attack", (int hours, LocalUnderAttack attack, TimeProvider time, ILogger<LocalUnderAttack> logger) =>
        {
            if (hours is < 1 or > 24)
            {
                return new ApiProblem(StatusCodes.Status400BadRequest, "range").ToResult();
            }

            var now = time.GetUtcNow();
            var until = now.AddHours(hours);
            attack.Start(new UnderAttack(now, until, "apiary protection under-attack"));
            LocalAttack.Started(logger, until);
            return Results.Json(new LocalAttackView(until), ApiJson.Options);
        });
        protection.MapDelete("/under-attack", (LocalUnderAttack attack, ILogger<LocalUnderAttack> logger) =>
        {
            attack.End();
            LocalAttack.Ended(logger);
            return Results.NoContent();
        });
        return group;
    }

    private static async ValueTask<object?> RequireLocalOperatorAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next) =>
        context.HttpContext.User.HasClaim(c => c.Type == ApiaryClaims.Local)
            ? await next(context)
            : new ApiProblem(StatusCodes.Status403Forbidden, "auth.forbidden").ToResult();
}
