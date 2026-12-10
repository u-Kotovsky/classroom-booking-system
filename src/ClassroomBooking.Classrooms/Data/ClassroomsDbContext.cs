using ClassroomBooking.Contracts;
using Microsoft.EntityFrameworkCore;

namespace ClassroomBooking.Classrooms.Data;

public sealed class ClassroomsDbContext : DbContext
{
    public ClassroomsDbContext(DbContextOptions<ClassroomsDbContext> options)
        : base(options)
    {
    }

    public DbSet<ClassroomEntity> Classrooms => Set<ClassroomEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var classroom = modelBuilder.Entity<ClassroomEntity>();

        classroom.ToTable("Classrooms");
        classroom.HasKey(item => item.Id);
        classroom.Property(item => item.Name).HasMaxLength(64).IsRequired();
        classroom.Property(item => item.Building).HasMaxLength(64).IsRequired();
        classroom.Property(item => item.Type).HasMaxLength(64).IsRequired();
        classroom.Property(item => item.Status).HasMaxLength(32).IsRequired();
        classroom.Property(item => item.Equipment).HasMaxLength(512).IsRequired();
        classroom.Property(item => item.NameKey).HasMaxLength(64).IsRequired();
        classroom.Property(item => item.BuildingKey).HasMaxLength(64).IsRequired();
        classroom.HasIndex(item => new { item.BuildingKey, item.NameKey }).IsUnique();
        classroom.HasIndex(item => item.Building);
        classroom.HasIndex(item => item.Type);

        classroom.HasData(
            new ClassroomEntity
            {
                Id = Guid.Parse("a3f1c8e2-5b7d-4e9a-8f2c-1d6e4a9b0c3f"),
                Name = "А-101",
                NameKey = "А-101",
                Building = "Корпус А",
                BuildingKey = "Корпус А",
                Capacity = 30,
                Type = "Лекционная",
                Status = ClassroomStatuses.Available
            },
            new ClassroomEntity
            {
                Id = Guid.Parse("a3f1c8e2-5b7d-4e9a-8f2c-1d6e4a9b0c40"),
                Name = "А-205",
                NameKey = "А-205",
                Building = "Корпус А",
                BuildingKey = "Корпус А",
                Capacity = 15,
                Type = "Семинарная",
                Status = ClassroomStatuses.Available
            },
            new ClassroomEntity
            {
                Id = Guid.Parse("a3f1c8e2-5b7d-4e9a-8f2c-1d6e4a9b0c41"),
                Name = "Б-310",
                NameKey = "Б-310",
                Building = "Корпус Б",
                BuildingKey = "Корпус Б",
                Capacity = 20,
                Type = "Компьютерный класс",
                Status = ClassroomStatuses.Available
            },
            new ClassroomEntity
            {
                Id = Guid.Parse("a3f1c8e2-5b7d-4e9a-8f2c-1d6e4a9b0c42"),
                Name = "Б-102",
                NameKey = "Б-102",
                Building = "Корпус Б",
                BuildingKey = "Корпус Б",
                Capacity = 25,
                Type = "Лабораторная",
                Status = ClassroomStatuses.Maintenance
            });
    }
}
