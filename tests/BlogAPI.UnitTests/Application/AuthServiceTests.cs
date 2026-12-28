using System.Text.Json;
using BlogAPI.Application.DTOs;
using BlogAPI.Application.Interfaces;
using BlogAPI.Application.Services;
using BlogAPI.Domain.Entities;
using BlogAPI.Domain.Interfaces;
using FluentAssertions;
using Moq;

namespace BlogAPI.UnitTests.Application;

public class AuthServiceTests
{
    private readonly Mock<IUserRepository> _userRepositoryMock;
    private readonly Mock<IPasswordService> _passwordServiceMock;
    private readonly Mock<ITokenService> _tokenServiceMock;
    private readonly AuthService _authService;

    public AuthServiceTests()
    {
        _userRepositoryMock = new Mock<IUserRepository>();
        _passwordServiceMock = new Mock<IPasswordService>();
        _tokenServiceMock = new Mock<ITokenService>();

        _authService = new AuthService(
            _userRepositoryMock.Object,
            _passwordServiceMock.Object,
            _tokenServiceMock.Object
        );
    }

    [Fact]
    public async Task Login_Should_ReturnToken_When_CredentialsAreValid()
    {
        var loginDto = new LoginDto("teste@email.com", "senha123");
        var user = new User("Teste", "teste@email.com", "hash_banco", "Author");
        const string expectedToken = "token_jwt_valido";

        _userRepositoryMock.Setup(r => r.GetByEmailAsync(loginDto.Email)).ReturnsAsync(user);

        _passwordServiceMock.Setup(p => p.Verify(loginDto.Password, user.PasswordHash)).Returns(true);

        _tokenServiceMock.Setup(t => t.GenerateToken(user)).Returns(expectedToken);

        var result = await _authService.LoginAsync(loginDto);

        result.Token.Should().Be(expectedToken);
        result.Username.Should().Be("Teste");
    }

    [Fact]
    public async Task Login_Should_ThrowException_When_UserNotFound()
    {
        _userRepositoryMock.Setup(r => r.GetByEmailAsync(It.IsAny<string>())).ReturnsAsync((User?)null);

        var act = async () => await _authService.LoginAsync(new LoginDto("email", "senha"));

        await act.Should().ThrowAsync<UnauthorizedAccessException>();
    }

    [Fact]
    public async Task Login_Should_ThrowException_When_PasswordIsWrong()
    {
        var user = new User("Teste", "teste@email.com", "hash_banco", "Author");

        _userRepositoryMock.Setup(r => r.GetByEmailAsync(user.Email)).ReturnsAsync(user);
        _passwordServiceMock.Setup(p => p.Verify("senha_errada", user.PasswordHash)).Returns(false);

        var act = async () => await _authService.LoginAsync(new LoginDto(user.Email, "senha_errada"));

        await act.Should().ThrowAsync<UnauthorizedAccessException>();
    }

    [Fact]
    public async Task Register_Should_CreateAuthor_When_RequestAsksForAdmin()
    {
        const string body = """{"name":"Teste","email":"teste@email.com","password":"senha123","role":"Admin"}""";
        var dto = JsonSerializer.Deserialize<RegisterUserDto>(body, JsonSerializerOptions.Web)!;

        _passwordServiceMock.Setup(p => p.Hash(dto.Password)).Returns("hash_banco");

        await _authService.RegisterAsync(dto);

        _userRepositoryMock.Verify(r => r.AddAsync(It.Is<User>(u => u.Role == "Author")), Times.Once);
    }
}