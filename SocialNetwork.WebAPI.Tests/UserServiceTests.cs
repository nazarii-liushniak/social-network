using System.Globalization;
using NSubstitute;
using NSubstitute.ReturnsExtensions;
using SocialNetwork.WebAPI.Errors;
using SocialNetwork.WebAPI.Helpers;
using SocialNetwork.WebAPI.Interfaces.Contexts;
using SocialNetwork.WebAPI.Interfaces.Repositories;
using SocialNetwork.WebAPI.Models.User;
using SocialNetwork.WebAPI.Services;

namespace SocialNetwork.WebAPI.Tests;

public class UserServiceTests
{
    private readonly TimeProvider _timeProvider = Substitute.For<TimeProvider>();
    private readonly IUserContext _userContext = Substitute.For<IUserContext>();
    private readonly IUserRepository _userRepository = Substitute.For<IUserRepository>();
    private readonly IFollowRepository _followRepository = Substitute.For<IFollowRepository>();
    private readonly IMessageRepository _messageRepository = Substitute.For<IMessageRepository>();
    private readonly ICommentRepository _commentRepository = Substitute.For<ICommentRepository>();
    private readonly ILikeRepository _likeRepository = Substitute.For<ILikeRepository>();

    private readonly UserService _userService;

    public UserServiceTests()
    {
        _userService = new(
            _timeProvider,
            _userContext,
            _userRepository,
            _followRepository,
            _messageRepository,
            _commentRepository,
            _likeRepository);
    }
    
    #region GetUserAsync Tests
    
    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(101)]
    public async Task GetUsersAsync_ShouldReturnValidationError_WhenLimitIsInvalid(int limit)
    {
        // Act
        var result = await _userService.GetUsersAsync(null, limit);
        
        // Assert
        Assert.True(result.IsFailed);
        Assert.IsType<ValidationError>(result.Errors.Single());
        Assert.Equal("Limit must be greater than 0 and less than 100", result.Errors.Single().Message);
        await _userRepository.DidNotReceive().GetUsersAsync(
            Arg.Any<DateTimeOffset?>(),
            Arg.Any<Guid?>(),
            Arg.Any<int>(),
            Arg.Any<CancellationToken>()
        );
    }

    [Theory]
    [InlineData(1)]
    [InlineData(50)]
    [InlineData(100)]
    public async Task GetUsersAsync_ShouldPassValidation_WhenLimitIsValid(int limit)
    {
        // Act
        var result = await _userService.GetUsersAsync(null, limit);
        
        // Assert
        Assert.True(result.IsSuccess);
        await _userRepository.Received(1).GetUsersAsync(
            Arg.Any<DateTimeOffset?>(),
            Arg.Any<Guid?>(),
            Arg.Any<int>(),
            Arg.Any<CancellationToken>()
        );
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public async Task GetUsersAsync_ShouldReturnFirstUsers_WhenCursorIsNull(string? cursor)
    {
        // Act
        var result = await _userService.GetUsersAsync(cursor, 1);
        
        // Assert
        Assert.True(result.IsSuccess);
        await _userRepository.Received(1).GetUsersAsync(
            null,
            null,
            Arg.Any<int>(),
            Arg.Any<CancellationToken>()
        );
    }

    [Theory]
    [InlineData("hello")]
    [InlineData("aGVsbG8=")]
    [InlineData("bm90LWEtZGF0ZXxub3QtYS1ndWlk")]
    [InlineData("MjAyNi0wOC0xOVQxNjoyODozMlp8bm90LWEtZ3VpZA==")]
    [InlineData("bm90LWEtZGF0ZXxlYzMyY2JjZS04YWYxLTQwZWQtYTQ5OC01NDBjYTBmMGMwYTQ=")]
    public async Task GetUsersAsync_ShouldReturnInvalidCursorError_WhenCursorIsMalformed(string? cursor)
    {
        // Act
        var result = await _userService.GetUsersAsync(cursor, 1);
        
        // Assert
        Assert.False(result.IsSuccess);
        Assert.IsType<InvalidCursorError>(result.Errors.Single());
        Assert.Equal("Cursor is invalid", result.Errors.Single().Message);
        await _userRepository.DidNotReceiveWithAnyArgs().GetUsersAsync(
            Arg.Any<DateTimeOffset?>(),
            Arg.Any<Guid?>(),
            Arg.Any<int>(),
            Arg.Any<CancellationToken>()
        );
    }

    [Fact]
    public async Task GetUsersAsync_ShouldReturnUsers_WhenCursorIsValid()
    {
        // Act
        var result = await _userService.GetUsersAsync("MjAyNi0wOC0xOVQxNjoyODozMlp8ZWMzMmNiY2UtOGFmMS00MGVkLWE0OTgtNTQwY2EwZjBjMGE0", 5);
        
        // Assert
        Assert.True(result.IsSuccess);
        await _userRepository.Received(1).GetUsersAsync(
            DateTimeOffset.Parse("2026-08-19T16:28:32Z", CultureInfo.InvariantCulture),
            Guid.Parse("ec32cbce-8af1-40ed-a498-540ca0f0c0a4", CultureInfo.InvariantCulture),
            Arg.Any<int>(),
            Arg.Any<CancellationToken>()
        );
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(5)]
    [InlineData(10)]
    public async Task GetUsersAsync_ShouldQueryOneMoreUsers_Always(int limit)
    {
        // Act
        var result = await _userService.GetUsersAsync(null, limit);
        
        // Assert
        Assert.True(result.IsSuccess);
        await _userRepository.Received(1).GetUsersAsync(
            Arg.Any<DateTimeOffset?>(),
            Arg.Any<Guid?>(),
            limit + 1,
            Arg.Any<CancellationToken>()
        );
    }

    [Fact]
    public async Task GetUsersAsync_ShouldPropagateCancellationToken_Always()
    {
        // Arrange
        using var cts = new CancellationTokenSource();
        
        // Act
        var result = await _userService.GetUsersAsync(null, 1, cts.Token);
        
        // Assert
        Assert.True(result.IsSuccess);
        await _userRepository.Received(1).GetUsersAsync(
            Arg.Any<DateTimeOffset?>(),
            Arg.Any<Guid?>(),
            Arg.Any<int>(),
            cts.Token
        );
    }

    [Fact]
    public async Task GetUsersAsync_ShouldReturnEmptyPage_WhenRepositoryReturnsNoUser()
    {
        // Arrange
        _userRepository.GetUsersAsync(
            Arg.Any<DateTimeOffset?>(),
            Arg.Any<Guid?>(),
            Arg.Any<int>(),
            Arg.Any<CancellationToken>()
        ).Returns([]);
        
        // Act
        var result = await _userService.GetUsersAsync(null, 1, CancellationToken.None);
        
        // Assert
        Assert.True(result.IsSuccess);
        Assert.Empty(result.Value.Items);
        Assert.Null(result.Value.NextCursor);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public async Task GetUsersAsync_ShouldReturnAllUsersWithoutNextCursor_WhenRepositoryReturnsFewerOrSameNumberUsersThanLimit(int limit)
    {
        // Arrange
        var mockUsers = new List<ShortProfileResponse>
        {
            new ShortProfileResponse()
            {
                Id = Guid.NewGuid(),
                Username = "user1",
                FullName = "Alice",
                ProfileImageUrl = null,
                Timestamp = DateTimeOffset.Now,
            },
            new ShortProfileResponse()
            {
                Id = Guid.NewGuid(),
                Username = "user2",
                FullName = "Bob",
                ProfileImageUrl = null,
                Timestamp = DateTimeOffset.Now,
            },
        };
        _userRepository.GetUsersAsync(
            Arg.Any<DateTimeOffset?>(),
            Arg.Any<Guid?>(),
            Arg.Is<int>(x => x > 1),
            Arg.Any<CancellationToken>()
        ).Returns(mockUsers);
        
        // Act
        var result = await _userService.GetUsersAsync(null, limit);
        
        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal(mockUsers, result.Value.Items);
        Assert.Null(result.Value.NextCursor);
    }

    [Fact]
    public async Task GetUsersAsync_ShouldReturnSlicedUsersAndNextCursor_WhenRepositoryReturnsMoreUsersThanLimit()
    {
        // Arrange
        var mockUsers = new List<ShortProfileResponse>
        {
            new ShortProfileResponse()
            {
                Id = Guid.NewGuid(),
                Username = "user1",
                FullName = "Alice",
                ProfileImageUrl = null,
                Timestamp = DateTimeOffset.Now,
            },
            new ShortProfileResponse()
            {
                Id = Guid.NewGuid(),
                Username = "user2",
                FullName = "Bob",
                ProfileImageUrl = null,
                Timestamp = DateTimeOffset.Now,
            },
            new ShortProfileResponse()
            {
                Id = Guid.NewGuid(),
                Username = "user3",
                FullName = "Jane",
                ProfileImageUrl = null,
                Timestamp = DateTimeOffset.Now,
            },
        };
        _userRepository.GetUsersAsync(
            Arg.Any<DateTimeOffset?>(),
            Arg.Any<Guid?>(),
            Arg.Is<int>(x => x == 3),
            Arg.Any<CancellationToken>()
            ).Returns(mockUsers);
        
        // Act
        var result = await _userService.GetUsersAsync(null, 2);
        
        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal(mockUsers.Take(2), result.Value.Items);
        var lastItem = result.Value.Items[^1];
        Assert.Equal(CursorHelper.GenerateCursor(lastItem.Timestamp, lastItem.Id), result.Value.NextCursor);
    }
    
    #endregion
    
    #region GetUserProfileAsync Tests

    [Fact]
    public async Task GetUserProfileAsync_ShouldReturnProfile_WhenAuthenticatedUserRequestsExistingProfile()
    {
        // Arrange
        Guid? currentUserId = Guid.NewGuid();
        _userContext.UserId.Returns(currentUserId);
        var userId = Guid.NewGuid();
        var profile = new ProfileResponse()
        {
            Id = userId,
            Username = "user1",
            FullName = "Alice",
            ProfileImageUrl = null,
            Description = null,
            FolloweesCount = 0,
            FollowersCount = 3,
            IsFollowedByMe = true,
        };
        _userRepository.GetUserProfileAsync(currentUserId, userId)
            .Returns(profile);
        
        // Act
        var result = await _userService.GetUserProfileAsync(userId);
        
        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal(profile, result.Value);
    }

    [Fact]
    public async Task GetUserProfileAsync_ShouldReturnProfile_WhenAnonymousUserRequestsExistingProfile()
    {
        // Arrange
        _userContext.UserId.ReturnsNull();
        var userId = Guid.NewGuid();
        var profile = new ProfileResponse()
        {
            Id = userId,
            Username = "user1",
            FullName = "Alice",
            ProfileImageUrl = null,
            Description = null,
            FolloweesCount = 0,
            FollowersCount = 3,
            IsFollowedByMe = null,
        };
        _userRepository.GetUserProfileAsync(null, userId)
            .Returns(profile);
        
        // Act
        var result = await _userService.GetUserProfileAsync(userId);
        
        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal(profile, result.Value);
    }

    [Fact]
    public async Task GetUserProfileAsync_ShouldReturnNotFoundError_WhenProfileDoesNotExist()
    {
        // Arrange
        _userRepository.GetUserProfileAsync(Arg.Any<Guid?>(), Arg.Any<Guid>())
            .ReturnsNull();
        var userId = Guid.NewGuid();
        
        // Act
        var result = await _userService.GetUserProfileAsync(userId);
        
        // Assert
        Assert.False(result.IsSuccess);
        Assert.IsType<NotFoundError>(result.Errors.Single());
        Assert.Equal($"User with ID {userId} not found", result.Errors.Single().Message);
    }

    [Fact]
    public async Task GetUserProfileAsync_ShouldPropagateCancellationTokenToRepository_Always()
    {
        // Arrange
        using var cts = new CancellationTokenSource();

        // Act
        await _userService.GetUserProfileAsync(Guid.NewGuid(), cts.Token);
        
        // Assert
        await _userRepository.Received(1).GetUserProfileAsync(
            Arg.Any<Guid?>(),
            Arg.Any<Guid>(),
            cts.Token);
    }
    
    #endregion
}