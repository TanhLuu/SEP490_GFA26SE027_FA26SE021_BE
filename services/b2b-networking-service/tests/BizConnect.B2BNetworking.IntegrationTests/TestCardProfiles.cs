using BizConnect.B2BNetworking.Application.BusinessCards;
using BizConnect.B2BNetworking.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
namespace BizConnect.B2BNetworking.IntegrationTests;
public sealed class TestCardOwnerProfile:IBusinessCardOwnerProfile {public Task<string>NameAsync(Guid a,CancellationToken ct)=>Task.FromResult("Representative");}
public sealed class TestCardProfiles(B2BNetworkingDbContext db):IBusinessCardProfiles
{
    public async Task<BusinessCardDetails>ReadAsync(Guid company,bool own,CancellationToken ct){
        var c=await db.Companies.AsNoTracking().SingleAsync(x=>x.CompanyId==company,ct);
        return new(company,c.DisplayName,own?"Representative":null,own?"Legal company":null,own?"1234567890":null,c.Description,
            own?"private@example.test":null,"0900000000","Public address",new DateOnly(2020,1,1),true,[new(Guid.NewGuid(),"Services")]);
    }
}
