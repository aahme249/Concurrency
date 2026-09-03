using System.Collections.Concurrent;
using System.Collections.Immutable;




public class ProfileService
{

    private readonly ConcurrentDictionary<int, ImmutableHashSet<int>> userFriends = new();

    public ProfileService() 
    {
    }

    public bool AddProfile(int user_id, int friend_id) 
    {
        var friends = userFriends.AddOrUpdate(
            user_id,
            _ => ImmutableHashSet.Create<int>(friend_id), 
            (_, set) => set.Add(friend_id)
        );
        return friends.Contains(friend_id);
    }

    public bool DeleteProfile(int user_id, int friend_id) 
    {
        if (userFriends.TryGetValue(user_id, out ImmutableHashSet<int> friends)) 
        {
            if (friends.Contains(friend_id)) 
            {
                Console.WriteLine("friend exist");
                friends.Remove(friend_id);
                return true;
            }
            else 
            {
                Console.WriteLine("not friend exist");
                return false;
            }
        }

        Console.WriteLine("friend does not exist and cannot be helped");
        return true;
    }
}

