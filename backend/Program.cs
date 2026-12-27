using Microsoft.EntityFrameworkCore;
var builder = WebApplication.CreateBuilder(args);
builder.Services.AddDbContext<RecruitmentDb>(o => o.UseSqlite("Data Source=hiretrack.db"));
builder.Services.AddCors(o => o.AddDefaultPolicy(p => p.WithOrigins(builder.Configuration["FrontendOrigin"] ?? "http://localhost:3000").AllowAnyHeader().AllowAnyMethod()));
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
var app = builder.Build();
app.UseCors();
app.UseSwagger(); app.UseSwaggerUI();
using (var scope = app.Services.CreateScope()) { var db = scope.ServiceProvider.GetRequiredService<RecruitmentDb>(); db.Database.EnsureCreated(); }
app.MapGet("/api/jobs", async (RecruitmentDb db) => await db.Jobs.OrderByDescending(j => j.Id).ToListAsync());
app.MapPost("/api/jobs", async (JobInput input, RecruitmentDb db) => { if(string.IsNullOrWhiteSpace(input.Title)||string.IsNullOrWhiteSpace(input.Company)) return Results.BadRequest("Title and company required"); var job = new Job { Title=input.Title.Trim(), Company=input.Company.Trim(), Location=input.Location?.Trim() ?? "Remote" }; db.Jobs.Add(job); await db.SaveChangesAsync(); return Results.Created($"/api/jobs/{job.Id}",job); });
app.MapGet("/api/jobs/{id:int}", async (int id, RecruitmentDb db) => await db.Jobs.FindAsync(id) is Job job ? Results.Ok(job) : Results.NotFound());
app.MapGet("/api/applications", async (RecruitmentDb db) => await db.Applications.OrderByDescending(a=>a.Id).ToListAsync());
app.MapPost("/api/applications", async (ApplicationInput input, RecruitmentDb db) => { if(string.IsNullOrWhiteSpace(input.Name)||!System.Net.Mail.MailAddress.TryCreate(input.Email,out var email)) return Results.BadRequest("Valid name and email required"); if(!await db.Jobs.AnyAsync(j=>j.Id==input.JobId)) return Results.NotFound("Job not found"); var normalized=email.Address.ToLowerInvariant(); if(await db.Applications.AnyAsync(a=>a.JobId==input.JobId && a.Email==normalized)) return Results.Conflict("Duplicate application"); var a=new CandidateApplication { Name=input.Name.Trim(), Email=normalized, JobId=input.JobId }; db.Applications.Add(a); try { await db.SaveChangesAsync(); } catch(DbUpdateException) { return Results.Conflict("Application could not be saved"); } return Results.Ok(a); });
app.MapPatch("/api/applications/{id:int}", async (int id, StageInput input, RecruitmentDb db) => { if(!new[]{"Applied","Screening","Interview","Offered","Hired","Rejected"}.Contains(input.Stage)) return Results.BadRequest("Invalid stage"); var a=await db.Applications.FindAsync(id); if(a is null) return Results.NotFound(); a.Stage=input.Stage; await db.SaveChangesAsync(); return Results.Ok(a); });
app.MapGet("/api/stats", async (RecruitmentDb db) => new { jobs=await db.Jobs.CountAsync(), applications=await db.Applications.CountAsync(), interviews=await db.Applications.CountAsync(a=>a.Stage=="Interview"), hired=await db.Applications.CountAsync(a=>a.Stage=="Hired") });
app.MapGet("/", () =>
    Results.Redirect("/swagger/index.html"));

app.MapGet("/health", () => Results.Ok(new
{
    status = "Healthy",
    application = "HireTrack API",
    version = "1.0.0",
    timestamp = DateTime.UtcNow
}));

app.Run();
record JobInput(string Title,string Company,string? Location);
record ApplicationInput(string Name,string Email,int JobId);
record StageInput(string Stage);
class Job { public int Id {get;set;} public string Title {get;set;}=""; public string Company {get;set;}=""; public string Location {get;set;}=""; }
class CandidateApplication { public int Id {get;set;} public string Name {get;set;}=""; public string Email {get;set;}=""; public int JobId {get;set;} public string Stage {get;set;}="Applied"; }
class RecruitmentDb(DbContextOptions<RecruitmentDb> options):DbContext(options) { public DbSet<Job> Jobs=>Set<Job>(); public DbSet<CandidateApplication> Applications=>Set<CandidateApplication>(); protected override void OnModelCreating(ModelBuilder b) { b.Entity<CandidateApplication>().HasIndex(a=>new{a.JobId,a.Email}).IsUnique(); b.Entity<CandidateApplication>().HasOne<Job>().WithMany().HasForeignKey(a=>a.JobId); } }
