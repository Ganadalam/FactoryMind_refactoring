using FactoryMind.Models;
using Xunit;

namespace FactoryMind.Tests;

public class UserContextTests
{
    [Fact]
    public void IsAuthenticated_ShouldBeFalse_WhenCurrentUserIsNull()
    {
        // Arrange
        var context = new UserContext();

        // Act
        bool isAuth = context.IsAuthenticated;

        // Assert
        Assert.False(isAuth);
    }

    [Fact]
    public void IsAdmin_ShouldBeTrue_WhenUserIsAdmin()
    {
        // Arrange
        var context = new UserContext
        {
            CurrentUser = new User { Id = "T1", Username = "Test", Password = "123", Role = "Admin" }
        };

        // Act & Assert
        Assert.True(context.IsAuthenticated);
        Assert.True(context.IsAdmin);
    }

    [Fact]
    public void IsAdmin_ShouldBeFalse_WhenUserIsNormal()
    {
        // Arrange
        var context = new UserContext
        {
            CurrentUser = new User { Id = "T1", Username = "Test", Password = "123", Role = "User" }
        };

        // Act & Assert
        Assert.True(context.IsAuthenticated);
        Assert.False(context.IsAdmin);
    }
}
