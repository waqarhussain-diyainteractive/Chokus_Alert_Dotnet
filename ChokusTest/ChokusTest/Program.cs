using ChokusAlert;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddOpenApi();
builder.Services.AddChokusAlert(builder.Configuration);

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseChokusAlert();
app.UseHttpsRedirection();
app.UseAuthorization();
app.MapControllers();

app.MapGet("/api/crash-test", () =>
{
    throw new Exception("?? Boom! Testing the Chokus Alert System in .NET 9");
});

app.Run();