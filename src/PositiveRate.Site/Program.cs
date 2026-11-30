using PositiveRate.Site;

var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();
app.MapPositiveRateSite();
app.Run();
