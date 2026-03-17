using System.Text.Json;

var builder = WebApplication.CreateBuilder(args);

// Add Swagger services
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();

// ==========================================
// STEP 5: CONFIGURE THE MIDDLEWARE PIPELINE
// Order is critical!
// ==========================================

// 1. ERROR-HANDLING MIDDLEWARE (Step 3)
// Catches unhandled exceptions and returns a consistent JSON error response.
app.Use(async (context, next) =>
{
    try
    {
        await next(context);
    }
    catch (Exception ex)
    {
        // Log the actual exception to the server console for debugging
        Console.WriteLine($"[CRITICAL ERROR] {ex.Message}");

        context.Response.StatusCode = StatusCodes.Status500InternalServerError;
        context.Response.ContentType = "application/json";

        // Return a standardized JSON error message
        var errorResponse = new { error = "Internal server error." };
        await context.Response.WriteAsync(JsonSerializer.Serialize(errorResponse));
    }
});

// 2. AUTHENTICATION MIDDLEWARE (Step 4)
// Validates a mock token from incoming requests.
app.Use(async (context, next) =>
{
    // Bypass authentication for Swagger UI so you can still view the docs
    if (context.Request.Path.StartsWithSegments("/swagger"))
    {
        await next(context);
        return;
    }

    // Check for a specific mock token: "Bearer techhive-secure-token"
    if (!context.Request.Headers.TryGetValue("Authorization", out var token) || token != "Bearer techhive-secure-token")
    {
        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        context.Response.ContentType = "application/json";

        var errorResponse = new { error = "Unauthorized access. Valid token required." };
        await context.Response.WriteAsync(JsonSerializer.Serialize(errorResponse));
        return; // Short-circuit the pipeline (stops the request from reaching the endpoints)
    }

    await next(context);
});

// 3. LOGGING MIDDLEWARE (Step 2)
// Logs the HTTP method, request path, and response status code.
app.Use(async (context, next) =>
{
    // Log the incoming request details
    var method = context.Request.Method;
    var path = context.Request.Path;

    // Continue down the pipeline
    await next(context);

    // Log the outgoing response status
    var statusCode = context.Response.StatusCode;
    Console.WriteLine($"[AUDIT LOG] Request: {method} {path} | Status: {statusCode}");
});

// ==========================================
// API ENDPOINTS & MOCK DATABASE
// ==========================================

var users = new List<User>
{
    new User { Id = 1, Name = "Alice Smith", Email = "alice@techhive.com", Department = "HR" },
    new User { Id = 2, Name = "Bob Jones", Email = "bob@techhive.com", Department = "IT" }
};

// GET: All Users
app.MapGet("/users", () => Results.Ok(users));

// GET: User by ID
app.MapGet("/users/{id}", (int id) =>
{
    var user = users.FirstOrDefault(u => u.Id == id);
    return user is not null ? Results.Ok(user) : Results.NotFound($"User with ID {id} not found.");
});

// POST: Add new User
app.MapPost("/users", (User newUser) =>
{
    if (string.IsNullOrWhiteSpace(newUser.Name) || string.IsNullOrWhiteSpace(newUser.Email))
        return Results.BadRequest("Name and Email are required.");

    newUser.Id = users.Any() ? users.Max(u => u.Id) + 1 : 1;
    users.Add(newUser);
    return Results.Created($"/users/{newUser.Id}", newUser);
});

// PUT: Update User
app.MapPut("/users/{id}", (int id, User updatedUser) =>
{
    var user = users.FirstOrDefault(u => u.Id == id);
    if (user is null) return Results.NotFound("User not found.");

    user.Name = updatedUser.Name;
    user.Email = updatedUser.Email;
    user.Department = updatedUser.Department;
    return Results.NoContent();
});

// DELETE: Remove User
app.MapDelete("/users/{id}", (int id) =>
{
    var user = users.FirstOrDefault(u => u.Id == id);
    if (user is null) return Results.NotFound("User not found.");

    users.Remove(user);
    return Results.NoContent();
});

// SPECIAL ENDPOINT TO TEST THE EXCEPTION MIDDLEWARE
app.MapGet("/crash", () =>
{
    throw new Exception("Simulated database failure!");
});

app.Run();

public class User
{
    public int Id { get; set; }
    public string? Name { get; set; }
    public string? Email { get; set; }
    public string? Department { get; set; }
}