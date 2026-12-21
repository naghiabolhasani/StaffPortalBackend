using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using System.Security.Claims;
using StaffPortal.Auth;
using StaffPortal.Interfaces;
using StaffPortal.Models;

namespace StaffPortal.Endpoints;

public static class SettlementPrintEndpoint
{
    public static void MapSettlementPrintEndpoint(this IEndpointRouteBuilder app)
    {
        app.MapGet("/comprehensive-customer-profile/print-user", async (ClaimsPrincipal user, ISettlementPrintService service) =>
        {
            if (!int.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var userId)) return Results.Unauthorized();
            var fullName = await service.GetPrintUserNameAsync(userId);
            return Results.Ok(new { fullName });
        })
            .RequireAuthorization()
            .RequirePermission("StaffMainPage.ComprehensiveCustomerProfiles");

        app.MapGet("/comprehensive-customer-profile/settlement-print/access", () => Results.Ok())
            .RequireAuthorization()
            .RequirePermission("StaffMainPage.ComprehensiveCustomerProfiles")
            .RequirePermission("ComprehensiveCustomerProfiles.PrintSettlement");

        app.MapPost("/comprehensive-customer-profile/settlement-print", async (SettlementPrintRequest request, ISettlementPrintService service) =>
        {
            if (request.ContractRef <= 0) return Results.BadRequest();
            var data = await service.GetAsync(request.ContractRef);
            return data == null ? Results.NotFound() : Results.Ok(data);
        })
            .RequireAuthorization()
            .RequirePermission("StaffMainPage.ComprehensiveCustomerProfiles")
            .RequirePermission("ComprehensiveCustomerProfiles.PrintSettlement");
    }
}
