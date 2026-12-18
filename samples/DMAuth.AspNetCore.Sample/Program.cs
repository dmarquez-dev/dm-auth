using DMAuth.AspNetCore;
using DMAuth.AspNetCore.Sample;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDmAuth(options =>
	builder.Configuration
		.GetSection("DmAuth")
		.Bind(options));

// AddDmAuth registers no authorization services, and UseAuthorization needs them.
builder.Services.AddAuthorization();

var app = builder.Build();

app.UseAuthentication();
app.UseAuthorization();

app.MapGet(
	"/",
	HomePage.Render)
	.AllowAnonymous();

app.MapDmAuthEndpoints();

app.Run();
