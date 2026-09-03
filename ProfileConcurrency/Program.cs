

ProfileService profileService = new ProfileService();


foreach (var friend_id in Enumerable.Range(1, 10)) 
{
    bool added = profileService.AddProfile(1, friend_id);
    Console.WriteLine($"Added friend {friend_id} to user 1 -> {added}");
}


profileService.DeleteProfile(1, 5);

profileService.AddProfile(1, 20);