using MetApi.Services;
using Microsoft.Extensions.Primitives;
using Microsoft.OpenApi.Models;
using System.Reflection;
using System.Threading.RateLimiting;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

// TODO ThoBa: add delegating handler for outgoing HTTP requests to MET API (external api's usually require keys or tokens).
builder.Services.AddHttpClient<MetHttpService>();

// TODO ThoBa: configure cors origins and allowed header/methods according to specs (in dev allow all headers/methods and
// define origins for possible front-end app access).
builder.Services.AddCors(o =>
{
    o.AddDefaultPolicy(policy =>
    {
        policy.WithOrigins("https://localhost:7200").AllowAnyHeader().AllowAnyMethod();
    });
});

builder.Services.AddAuthentication(ApiKeyOptions.Scheme)
    .AddScheme<ApiKeyOptions, ApiKeyAuthHandler>(ApiKeyOptions.Scheme, null);

// TODO ThoBa: add authorization policies if needed!

// Rate limiting to prevent dos attacks: max 100 requests per minute per API key or IP address.
builder.Services.AddRateLimiter(options =>
{
    options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(httpContext =>
    {
        // Limit by API key (if provided), else by IP address.
        string key = httpContext.Request.Headers.TryGetValue(ApiKeyOptions.HeaderName, out StringValues apiKey)
            ? apiKey.ToString() : httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        return RateLimitPartition.GetFixedWindowLimiter(key, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 100,
            Window = TimeSpan.FromMinutes(1),
            QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
            QueueLimit = 0
        });
    });
    options.OnRejected = async (context, cancellationToken) =>
    {
        context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
        await context.HttpContext.Response.WriteAsync("Too many requests. Please try again later...", cancellationToken).ConfigureAwait(false);
    };
});

// TODO ThoBa: consider using built-in response chaching or implement custom caching middleware if needed!

builder.Services.AddControllers();

// Learn more about configuring Swagger/OpenAPI at https://aka.ms/aspnetcore/swashbuckle
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.AddSecurityDefinition("ApiKey", new OpenApiSecurityScheme
    {
        In = ParameterLocation.Header,
        Name = ApiKeyOptions.HeaderName,
        Type = SecuritySchemeType.ApiKey,
        Description = "Please provide your API key..."
    });
    options.AddSecurityRequirement(new OpenApiSecurityRequirement 
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference
                {
                    Type = ReferenceType.SecurityScheme,
                    Id = "ApiKey"
                }
            },
            Array.Empty<string>()
        }
    });
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "Meteorological Datasets API",
        Version = "0.1.0",
        Description = "This API provides strongly-typed datasets from SMHI open-data api."
    });
    options.CustomOperationIds(e => $"{e.ActionDescriptor.RouteValues["controller"]}{e.ActionDescriptor.RouteValues["action"]}");
    // Set the comments path for the Swagger JSON and UI.
    var xmlPath = Path.Combine(AppContext.BaseDirectory, $"{Assembly.GetExecutingAssembly().GetName().Name}.xml");
    options.IncludeXmlComments(xmlPath);
});

WebApplication app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
    // Exception middleware route in dev -> response message 500 including stacktrace!
    app.UseExceptionHandler("/deverror");
}
else
{
    // Exception middleware route for production -> well-formed 500 response!
    app.UseExceptionHandler("/error");
}

app.UseHttpsRedirection();
app.UseCors();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

await app.RunAsync().ConfigureAwait(false);


// ThoBa note: declaring a partial Program entry point class is required for the AspNetcore.Mvc.Testing
// package to work correctly (deps.json file is not copied otherwise and entry point cannot be found)!
#if DEBUG
public partial class Program { }
#endif