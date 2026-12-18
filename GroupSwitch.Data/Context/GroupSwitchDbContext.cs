using GroupSwitch.Data.Models;
using Microsoft.EntityFrameworkCore;

namespace GroupSwitch.Data.Context
{
    public class GroupSwitchDbContext : DbContext
    {
        public GroupSwitchDbContext(DbContextOptions<GroupSwitchDbContext> options) : base(options)
        {
        }

        // DbSets

        public DbSet<Student> Students { get; set; }

        public DbSet<StudyBlock> StudyBlocks { get; set; }

        public DbSet<PedagogicalGroup> PedagogicalGroups { get; set; }

        public DbSet<Assignment> Assignments { get; set; }

        public DbSet<ChangeRequest> ChangeRequests { get; set; }

        public DbSet<Activity> Activities { get; set; }

        public DbSet<StudentActivity> StudentActivities { get; set; }

        public DbSet<VirtualCategory> VirtualCategories { get; set; }

        public DbSet<StudentVirtualCategory> StudentVirtualCategories { get; set; }

        public DbSet<ScheduledSession> ScheduledSessions { get; set; }

        public DbSet<AppUser> Users { get; set; }

        public DbSet<HyperplanningSync> HyperplanningSyncs { get; set; }

        public DbSet<Notification> Notifications { get; set; }

        public DbSet<NotificationRead> NotificationReads { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // Student

            modelBuilder.Entity<Student>()
                .HasIndex(s => s.StudentNumber)
                .IsUnique();

            modelBuilder.Entity<Student>()
                .HasIndex(s => s.Email)
                .IsUnique();


            // StudyBlock

            modelBuilder.Entity<StudyBlock>()
                .HasIndex(b => b.Name)
                .IsUnique();


            // PedagogicalGroup

            modelBuilder.Entity<PedagogicalGroup>()
                .HasIndex(g => new { g.StudyBlockId, g.Name })
                .IsUnique();

            modelBuilder.Entity<PedagogicalGroup>()
                .ToTable(t => t.HasCheckConstraint(
                    "CK_Group_Capacity",
                    "Capacity > 0"));

            modelBuilder.Entity<PedagogicalGroup>()
                .HasOne(g => g.StudyBlock)
                .WithMany(b => b.Groups)
                .HasForeignKey(g => g.StudyBlockId)
                .OnDelete(DeleteBehavior.Restrict);


            // Assignment

            modelBuilder.Entity<Assignment>()
                .HasIndex(a => new { a.StudentId, a.StudyBlockId })
                .IsUnique();

            modelBuilder.Entity<Assignment>()
                .HasOne(a => a.Student)
                .WithMany(s => s.Assignments)
                .HasForeignKey(a => a.StudentId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Assignment>()
                .HasOne(a => a.StudyBlock)
                .WithMany(b => b.Assignments)
                .HasForeignKey(a => a.StudyBlockId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Assignment>()
                .HasOne(a => a.Group)
                .WithMany(g => g.Assignments)
                .HasForeignKey(a => new
                {
                    a.GroupId,
                    a.StudyBlockId
                })
                .HasPrincipalKey(g => new
                {
                    g.Id,
                    g.StudyBlockId
                })
                .OnDelete(DeleteBehavior.Restrict);


            // ChangeRequest

            modelBuilder.Entity<ChangeRequest>()
                .HasOne(c => c.Assignment)
                .WithMany()
                .HasForeignKey(c => new
                {
                    c.AssignmentId,
                    c.StudyBlockId
                })
                .HasPrincipalKey(a => new
                {
                    a.Id,
                    a.StudyBlockId
                })
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<ChangeRequest>()
                .HasOne(c => c.CurrentGroup)
                .WithMany()
                .HasForeignKey(c => new
                {
                    c.CurrentGroupId,
                    c.StudyBlockId
                })
                .HasPrincipalKey(g => new
                {
                    g.Id,
                    g.StudyBlockId
                })
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<ChangeRequest>()
                .HasOne(c => c.DesiredGroup)
                .WithMany()
                .HasForeignKey(c => new
                {
                    c.DesiredGroupId,
                    c.StudyBlockId
                })
                .HasPrincipalKey(g => new
                {
                    g.Id,
                    g.StudyBlockId
                })
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<ChangeRequest>()
                .ToTable(t => t.HasCheckConstraint(
                    "CK_ChangeRequest_DifferentGroup",
                    "CurrentGroupId <> DesiredGroupId"));

            modelBuilder.Entity<ChangeRequest>()
                .ToTable(t => t.HasCheckConstraint(
                    "CK_ChangeRequest_Reason",
                    "length(trim(Reason)) BETWEEN 1 AND 1000"));

            modelBuilder.Entity<ChangeRequest>()
                .ToTable(t => t.HasCheckConstraint(
                    "CK_ChangeRequest_Status",
                    "Status IN (0, 1, 2)"));


            // Activity

            modelBuilder.Entity<Activity>()
                .HasOne(a => a.StudyBlock)
                .WithMany()
                .HasForeignKey(a => a.StudyBlockId)
                .OnDelete(DeleteBehavior.Restrict);


            // StudentActivity

            modelBuilder.Entity<StudentActivity>()
                .HasIndex(s => new
                {
                    s.StudentId,
                    s.ActivityId
                })
                .IsUnique();

            modelBuilder.Entity<StudentActivity>()
                .HasOne(s => s.Student)
                .WithMany(s => s.StudentActivities)
                .HasForeignKey(s => s.StudentId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<StudentActivity>()
                .HasOne(s => s.Activity)
                .WithMany(a => a.StudentActivities)
                .HasForeignKey(s => s.ActivityId)
                .OnDelete(DeleteBehavior.Restrict);


            // VirtualCategory

            modelBuilder.Entity<VirtualCategory>()
                .HasIndex(v => v.Name)
                .IsUnique();


            // StudentVirtualCategory

            modelBuilder.Entity<StudentVirtualCategory>()
                .HasIndex(s => new
                {
                    s.StudentId,
                    s.VirtualCategoryId
                })
                .IsUnique();

            modelBuilder.Entity<StudentVirtualCategory>()
                .HasOne(s => s.Student)
                .WithMany(s => s.StudentVirtualCategories)
                .HasForeignKey(s => s.StudentId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<StudentVirtualCategory>()
                .HasOne(s => s.VirtualCategory)
                .WithMany(v => v.StudentVirtualCategories)
                .HasForeignKey(s => s.VirtualCategoryId)
                .OnDelete(DeleteBehavior.Restrict);


            // ScheduledSession

            modelBuilder.Entity<ScheduledSession>()
                .ToTable(t => t.HasCheckConstraint(
                    "CK_Session_Time",
                    "EndTime > StartTime"));

            modelBuilder.Entity<ScheduledSession>()
                .HasOne(s => s.Activity)
                .WithMany(a => a.ScheduledSessions)
                .HasForeignKey(s => s.ActivityId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<ScheduledSession>()
                .Property(s => s.HyperplanningGroupLabel)
                .HasMaxLength(10);

            modelBuilder.Entity<ScheduledSession>()
                .ToTable(t => t.HasCheckConstraint(
                    "CK_Session_GroupChoice",
                    "(PedagogicalGroupId IS NOT NULL AND HyperplanningGroupLabel IS NULL) " +
                    "OR (PedagogicalGroupId IS NULL AND HyperplanningGroupLabel IS NOT NULL)"));

            modelBuilder.Entity<ScheduledSession>()
                .HasOne(s => s.PedagogicalGroup)
                .WithMany(g => g.ScheduledSessions)
                .HasForeignKey(s => s.PedagogicalGroupId)
                .OnDelete(DeleteBehavior.Restrict);


            // Hyperplanning Import

            modelBuilder.Entity<ScheduledSession>()
                .HasIndex(s => s.SourceKey)
                .IsUnique();

            modelBuilder.Entity<ScheduledSession>()
                .HasIndex(s => new
                {
                    s.AcademicYear,
                    s.HyperplanningWeek,
                    s.PedagogicalGroupId
                });

            modelBuilder.Entity<ScheduledSession>()
                .HasIndex(s => new
                {
                    s.ActivityId,
                    s.HyperplanningGroupLabel,
                    s.StartTime
                });

            modelBuilder.Entity<HyperplanningSync>()
                .HasIndex(s => new
                {
                    s.AcademicYear,
                    s.Promotion,
                    s.Week
                })
                .IsUnique();

            modelBuilder.Entity<Activity>()
                .HasIndex(a => new
                {
                    a.StudyBlockId,
                    a.Name
                });


            // AppUser

            modelBuilder.Entity<AppUser>()
                .HasIndex(u => u.Username)
                .IsUnique();

            modelBuilder.Entity<AppUser>()
                .HasIndex(u => u.StudentId)
                .IsUnique();

            modelBuilder.Entity<AppUser>()
                .HasOne(u => u.Student)
                .WithMany()
                .HasForeignKey(u => u.StudentId)
                .OnDelete(DeleteBehavior.Restrict);


            // Notification

            modelBuilder.Entity<Notification>()
                .HasIndex(n => n.StudentId);

            modelBuilder.Entity<Notification>()
                .HasIndex(n => n.ChangeRequestId);


            // NotificationRead

            modelBuilder.Entity<NotificationRead>()
                .HasKey(n => new
                {
                    n.NotificationId,
                    n.UserId
                });

            modelBuilder.Entity<NotificationRead>()
                .HasOne<Notification>()
                .WithMany()
                .HasForeignKey(n => n.NotificationId)
                .OnDelete(DeleteBehavior.Cascade);
        }
    }
}