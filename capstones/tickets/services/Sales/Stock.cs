using StackExchange.Redis;

public enum Claim { Yes, SoldOut, AlreadyHasOne }

// The number of free tickets lives in Redis. The script runs as one single step, so nobody can get in between.
public class Stock(IConnectionMultiplexer redis)
{
    private const string Script = """
        if redis.call('SISMEMBER', KEYS[2], ARGV[1]) == 1 then return -1 end
        if tonumber(redis.call('GET', KEYS[1]) or '0') <= 0 then return 0 end
        redis.call('DECR', KEYS[1])
        redis.call('SADD', KEYS[2], ARGV[1])
        return 1
        """;

    private IDatabase Db => redis.GetDatabase();

    public async Task<Claim> TakeAsync(string customer) =>
        (int)await Db.ScriptEvaluateAsync(Script, ["concert:left", "concert:buyers"], [customer]) switch
        {
            1 => Claim.Yes,
            0 => Claim.SoldOut,
            _ => Claim.AlreadyHasOne
        };

    public async Task GiveBackAsync(string customer)
    {
        if (await Db.SetRemoveAsync("concert:buyers", customer)) await Db.StringIncrementAsync("concert:left");
    }

    public async Task<long> LeftAsync() => (long)await Db.StringGetAsync("concert:left");

    public async Task OpenAsync(int tickets)
    {
        await Db.KeyDeleteAsync("concert:buyers");
        await Db.StringSetAsync("concert:left", tickets);
    }
}
