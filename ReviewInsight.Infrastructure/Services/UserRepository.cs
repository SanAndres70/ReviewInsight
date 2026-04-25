using Microsoft.EntityFrameworkCore;
using Npgsql;
using ReviewInsight.Application.Exceptions;
using ReviewInsight.Application.Models.Domain;
using ReviewInsight.Application.Services.Interfaces;
using ReviewInsight.Infrastructure.Persistence;
using ReviewInsight.Infrastructure.Persistence.Entities;

namespace ReviewInsight.Infrastructure.Services;

public sealed class UserRepository : IUserRepository
{
    private readonly ReviewInsightDbContext _dbContext;

    public UserRepository(ReviewInsightDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<UserAccount?> FindByEmailAsync(string normalizedEmail)
    {
        var entity = await _dbContext.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(user => user.Email == normalizedEmail);

        return entity is null ? null : Map(entity);
    }

    public async Task<UserAccount?> FindByIdAsync(Guid userId)
    {
        var entity = await _dbContext.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(user => user.Id == userId);

        return entity is null ? null : Map(entity);
    }

    public async Task<UserAccount> CreateAsync(UserAccount user)
    {
        var entity = new UserEntity
        {
            Id = user.Id,
            Email = user.Email,
            DisplayName = user.DisplayName,
            PasswordHash = user.PasswordHash,
            CreatedAtUtc = user.CreatedAtUtc
        };

        _dbContext.Users.Add(entity);

        try
        {
            await _dbContext.SaveChangesAsync();
        }
        catch (DbUpdateException exception) when (IsDuplicateEmailViolation(exception))
        {
            throw new ConflictException("Пользователь с таким email уже зарегистрирован.");
        }

        return Map(entity);
    }

    private static bool IsDuplicateEmailViolation(DbUpdateException exception)
    {
        if (exception.InnerException is PostgresException postgresException)
        {
            return postgresException.SqlState == PostgresErrorCodes.UniqueViolation
                   && string.Equals(postgresException.TableName, "users", StringComparison.OrdinalIgnoreCase)
                   && (string.Equals(postgresException.ColumnName, "email", StringComparison.OrdinalIgnoreCase)
                       || string.Equals(postgresException.ConstraintName, "IX_users_email", StringComparison.OrdinalIgnoreCase));
        }

        return exception.InnerException?.Message.Contains("users", StringComparison.OrdinalIgnoreCase) == true
               && exception.InnerException.Message.Contains("email", StringComparison.OrdinalIgnoreCase)
               && exception.InnerException.Message.Contains("unique", StringComparison.OrdinalIgnoreCase);
    }

    private static UserAccount Map(UserEntity entity)
    {
        return new UserAccount
        {
            Id = entity.Id,
            Email = entity.Email,
            DisplayName = entity.DisplayName,
            PasswordHash = entity.PasswordHash,
            CreatedAtUtc = entity.CreatedAtUtc
        };
    }
}
