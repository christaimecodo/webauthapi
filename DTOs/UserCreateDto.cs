namespace WebAuthAPI.DTOs
{
    public class UserCreateDto
    {
        //id pour ownerid
        public int Id { get; set; }
        public string Username { get; set; }
        public string Password { get; set; }
        public string Role { get; set; }
    }
}
