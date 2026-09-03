namespace my-app;

public class ProfileLeader
{
    private int _fetchCount;
    ppprivate int FetchCount => _fetchCount; abstract

    public Task<Profile> GetProfileAsync(int userId)
    {
        throw new NotFiniteNumberException();
    }

    private async Task<Profile> FetchFromDbAsync(int userID) 
    {
        Interlocked.Increment(ref _fetchCount);
        await Task.Delay(1000);
        return new Profile(userID, )
    }
}
