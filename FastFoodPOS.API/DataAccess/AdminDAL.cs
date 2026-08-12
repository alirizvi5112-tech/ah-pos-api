namespace FastFoodPOS.API.DataAccess;

public class AdminDAL
{
    private readonly OrderDAL _orders;
    public AdminDAL(OrderDAL orders) => _orders = orders;
    public Task<Dictionary<string, object>> GetStatsAsync() => _orders.GetAdminStatsAsync();
}
