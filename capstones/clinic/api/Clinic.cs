using Microsoft.EntityFrameworkCore;

public class Doctor
{
    public int Id { get; set; }
    public required string Name { get; set; }
    public required string Field { get; set; }
}

public class Appointment
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public int DoctorId { get; set; }
    public Doctor? Doctor { get; set; }
    public required string Patient { get; set; }
    public DateTime Start { get; set; }
    public bool ReminderSent { get; set; }
}

public class ClinicDb(DbContextOptions<ClinicDb> options) : DbContext(options)
{
    public DbSet<Doctor> Doctors => Set<Doctor>();
    public DbSet<Appointment> Appointments => Set<Appointment>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<Appointment>().HasIndex(a => new { a.DoctorId, a.Start }).IsUnique();
        model.Entity<Doctor>().HasData(
            new Doctor { Id = 1, Name = "Dr Ada Bright", Field = "Family doctor" },
            new Doctor { Id = 2, Name = "Dr Ben Stone", Field = "Dentist" });
    }
}
