using ClassroomBooking.Contracts;
using Microsoft.EntityFrameworkCore;

namespace ClassroomBooking.Users.Data;

public sealed class UsersDbContext : DbContext
{
    public UsersDbContext(DbContextOptions<UsersDbContext> options)
        : base(options)
    {
    }

    public DbSet<UserEntity> Users => Set<UserEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var user = modelBuilder.Entity<UserEntity>();

        user.ToTable("Users");
        user.HasKey(item => item.Id);
        user.Property(item => item.FullName).HasMaxLength(128).IsRequired();
        user.Property(item => item.Email).HasMaxLength(128).IsRequired().HasColumnType("citext");
        user.Property(item => item.Role).HasMaxLength(32).IsRequired();
        user.HasIndex(item => item.Email).IsUnique();

        user.HasData(
            new UserEntity
            {
                Id = Guid.Parse("11111111-1111-4111-8111-111111111111"),
                FullName = "Администратор системы",
                Email = "admin@edu.local",
                PasswordHash = string.Empty,
                Role = UserRoles.Admin
            },
            new UserEntity
            {
                Id = Guid.Parse("22222222-2222-4222-8222-222222222222"),
                FullName = "Иванов И.И.",
                Email = "ivanov@edu.local",
                PasswordHash = string.Empty,
                Role = UserRoles.Teacher
            },
            new UserEntity
            {
                Id = Guid.Parse("33333333-3333-4333-8333-333333333333"),
                FullName = "Петров П.П.",
                Email = "petrov@edu.local",
                PasswordHash = string.Empty,
                Role = UserRoles.Student
            });
    }
}
