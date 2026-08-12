using FastFoodPOS.API.DataAccess;

namespace FastFoodPOS.API.Services;

public class AdminService
{
    private readonly AdminDAL _dal;
    public AdminService(AdminDAL dal) => _dal = dal;
    public Task<Dictionary<string, object>> GetStatsAsync() => _dal.GetStatsAsync();
}
