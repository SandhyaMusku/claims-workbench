using System.Text.Json.Serialization;
using ClaimsWorkbench.Api.Data;
using ClaimsWorkbench.Api.Services;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers(o => o.Filters.Add<ClaimsWorkbench.Api.Middleware.ApiExceptionFilter>())
    .AddJsonOptions(o =>
        o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

builder.Services.AddDbContext<ClaimsDbContext>(o => o.UseSqlite("Data Source=claims.db"));
builder.Services.AddScoped<IClaimService, ClaimService>();
builder.Services.AddScoped<IClaimQueryService, ClaimQueryService>();
builder.Services.AddScoped<IClaimActivityService, ClaimActivityService>();
builder.Services.AddCors(o => o.AddDefaultPolicy(p =>
    p.WithOrigins("http://localhost:4200").AllowAnyHeader().AllowAnyMethod()));

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<ClaimsDbContext>();
    await db.Database.EnsureCreatedAsync();
    await Seed.RunAsync(db);
}

app.UseCors();
app.MapControllers();
app.Run();