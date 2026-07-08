using Microsoft.EntityFrameworkCore;
using Npgsql;
using ReviewInsight.Application.Exceptions;
using ReviewInsight.Application.Models.Domain;
using ReviewInsight.Application.Services.Interfaces;
using ReviewInsight.Infrastructure.Persistence;
using ReviewInsight.Infrastructure.Persistence.Mappers;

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

        return entity is null ? null : UserEntityMapper.ToDomain(entity);
    }

    public async Task<UserAccount?> FindByIdAsync(Guid userId)
    {
        var entity = await _dbContext.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(user => user.Id == userId);

        return entity is null ? null : UserEntityMapper.ToDomain(entity);
    }

    public async Task<UserAccount> CreateAsync(UserAccount user)
    {
        var entity = UserEntityMapper.ToEntity(user);

        _dbContext.Users.Add(entity);

        try
        {
            await _dbContext.SaveChangesAsync();
        }
        catch (DbUpdateException exception) when (IsDuplicateEmailViolation(exception))
        {
            throw new ConflictException("Пользователь с таким email уже зарегистрирован.");
        }

        return UserEntityMapper.ToDomain(entity);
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
}
