using JobFinder.Infrastructure.Email;

namespace JobFinder.Tests.Infrastructure.Email;

public class EmailOptionsTests
{
    [Theory]
    [InlineData("abcd efgh ijkl mnop", "abcdefghijklmnop")]
    [InlineData("abcdefghijklmnop", "abcdefghijklmnop")]
    [InlineData("my pass phrase", "my pass phrase")]
    public void LoginPassword_DropsOnlyTheSpacesOfAnAppPassword(string password, string login) =>
        Assert.Equal(login, new EmailOptions { Password = password }.LoginPassword);
}
