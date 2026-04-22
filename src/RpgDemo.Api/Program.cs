using RpgDemo.Api.Helpers;
using RpgDemo.Business;
using RpgDemo.Data;

var builder = WebApplication.CreateBuilder(args);

builder.Services
    .AddData(builder.Configuration)
    .AddBusiness(builder.Configuration);

builder.Services.AddJwtAuthentication(builder.Configuration, builder.Environment);
builder.Services.AddAuthorizationPolicies();
builder.Services.AddControllers();
builder.Services.AddOpenApi();
builder.Services.AddSwaggerWithJwt();

var app = builder.Build();

app.ApplyMigrations();
app.UseAppMiddleware();
app.UseSwaggerInDevelopment();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.MapSwagger();

app.Run();
