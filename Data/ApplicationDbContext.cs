using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using ClassApp.Models;


namespace ClassApp.Data
{
    public class ApplicationDbContext : IdentityDbContext<ApplicationUser>
    {
        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
            : base(options)
        {
        }

        public DbSet<Classroom> Classrooms { get; set; }
        public DbSet<Reservation> Reservations { get; set; }
        public DbSet<Term> Terms { get; set; }
        public DbSet<Feedback> Feedbacks { get; set; }
        public DbSet<Log> Logs { get; set; }

        public DbSet<Contact> Contacts { get; set; }


        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // Classroom - Reservation Relationship (One-to-Many)
            modelBuilder.Entity<Reservation>()
                .HasOne(r => r.Classroom)
                .WithMany()
                .HasForeignKey(r => r.ClassroomId)
                .OnDelete(DeleteBehavior.Restrict); // Avoid conflicts during deletion.

            // ApplicationUser - Reservation Relationship (One-to-Many)
            modelBuilder.Entity<Reservation>()
                .HasOne(r => r.Instructor)
                .WithMany()
                .HasForeignKey(r => r.InstructorId)
                .OnDelete(DeleteBehavior.Restrict);

            // ApplicationUser - Feedback Relationship (One-to-Many)
            modelBuilder.Entity<Feedback>()
                .HasOne(f => f.Instructor)
                .WithMany()
                .HasForeignKey(f => f.InstructorId)
                .OnDelete(DeleteBehavior.Cascade); // If the user is deleted, the feedback should also be deleted.

            // Term - Reservation Relationship (One-to-Many)
            modelBuilder.Entity<Reservation>()
                .HasOne(r => r.Term)
                .WithMany()
                .HasForeignKey(r => r.TermId)
                .OnDelete(DeleteBehavior.Restrict);

            // Log - ApplicationUser Relationship (One-to-Many)
            modelBuilder.Entity<Log>()
                .HasOne(l => l.User)
                .WithMany()
                .HasForeignKey(l => l.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            // Status için enum conversion
            modelBuilder.Entity<Reservation>()
                .Property(r => r.Status)
                .HasConversion<string>(); // "Pending", "Approved", "Rejected" olarak kaydeder

            // Classroom Name için unique constraint
            modelBuilder.Entity<Classroom>()
                .HasIndex(c => c.Name)
                .IsUnique();

            // Term date validation
            modelBuilder.Entity<Term>()
                .HasCheckConstraint("CK_Term_Dates", "EndDate > StartDate");
        }
    }
}