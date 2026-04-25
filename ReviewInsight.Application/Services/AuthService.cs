using System.Net.Mail;
using ReviewInsight.Application.Exceptions;
using ReviewInsight.Application.Models.Domain;
using ReviewInsight.Application.Services.Interfaces;

namespace ReviewInsight.Application.Services;

public sealed class AuthService : IAuthService
{
    private readonly IUserRepository _userRepository;
    private readonly IPasswordHashService _passwordHashService;
    private readonly ITokenService _tokenService;

    public AuthService(
        IUserRepository userRepository,
        IPasswordHashService passwordHashService,
        ITokenService tokenService)
    {
        _userRepository = userRepository;
        _passwordHashService = passwordHashService;
        _tokenService = tokenService;
    }

    public async Task<AuthResult> RegisterAsync(RegisterUserCommand command)
    {
        if (command is null)
            throw new ArgumentException("Запрос на регистрацию не передан.");

        var normalizedEmail = NormalizeAndValidateEmail(command.Email);
        var displayName = NormalizeAndValidateDisplayName(command.DisplayName);
        ValidatePassword(command.Password);

        var existingUser = await _userRepository.FindByEmailAsync(normalizedEmail);
        if (existingUser is not null)
            throw new ConflictException("Пользователь с таким email уже зарегистрирован.");

        var user = new UserAccount
        {
            Id = Guid.NewGuid(),
            Email = normalizedEmail,
            DisplayName = displayName,
            CreatedAtUtc = DateTime.UtcNow
        };

        user.PasswordHash = _passwordHashService.HashPassword(user, command.Password);

        var createdUser = await _userRepository.CreateAsync(user);
        return _tokenService.CreateAuthResult(createdUser);
    }

    public async Task<AuthResult> LoginAsync(LoginUserCommand command)
    {
        if (command is null)
            throw new ArgumentException("Запрос на авторизацию не передан.");

        var normalizedEmail = NormalizeAndValidateEmail(command.Email);
        if (string.IsNullOrWhiteSpace(command.Password))
            throw new ArgumentException("Пароль обязателен.");

        var user = await _userRepository.FindByEmailAsync(normalizedEmail);
        if (user is null || !_passwordHashService.VerifyPassword(user, user.PasswordHash, command.Password))
            throw new AuthenticationException("Неверный email или пароль.");

        return _tokenService.CreateAuthResult(user);
    }

    public async Task<UserAccount> GetRequiredUserByIdAsync(Guid userId)
    {
        if (userId == Guid.Empty)
            throw new ArgumentException("Некорректный идентификатор пользователя.");

        var user = await _userRepository.FindByIdAsync(userId);
        if (user is null)
            throw new KeyNotFoundException("Пользователь не найден.");

        return user;
    }

    private static string NormalizeAndValidateEmail(string email)
    {
        if (string.IsNullOrWhiteSpace(email))
            throw new ArgumentException("Email обязателен.");

        var normalizedEmail = email.Trim().ToLowerInvariant();

        try
        {
            _ = new MailAddress(normalizedEmail);
            return normalizedEmail;
        }
        catch (FormatException)
        {
            throw new ArgumentException("Укажите корректный email.");
        }
    }

    private static string NormalizeAndValidateDisplayName(string displayName)
    {
        if (string.IsNullOrWhiteSpace(displayName))
            throw new ArgumentException("Имя пользователя обязательно.");

        var normalized = displayName.Trim();

        if (normalized.Length < 2)
            throw new ArgumentException("Имя пользователя должно содержать минимум 2 символа.");

        if (normalized.Length > 100)
            throw new ArgumentException("Имя пользователя не должно превышать 100 символов.");

        return normalized;
    }

    private static void ValidatePassword(string password)
    {
        if (string.IsNullOrWhiteSpace(password))
            throw new ArgumentException("Пароль обязателен.");

        if (password.Length < 8)
            throw new ArgumentException("Пароль должен содержать минимум 8 символов.");

        if (!password.Any(char.IsLetter) || !password.Any(char.IsDigit))
            throw new ArgumentException("Пароль должен содержать хотя бы одну букву и одну цифру.");
    }
}
