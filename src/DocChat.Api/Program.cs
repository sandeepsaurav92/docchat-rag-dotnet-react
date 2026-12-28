using System.Text;
using DocChat.Core;
using DocChat.Infrastructure;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);

// --- RAG services -----------------------------------------------------------
// With Azure OpenAI configured: real embeddings + Semantic Kernel answers.
// Without keys: local hash embeddings + extractive answers, so the project
// runs anywhere with zero setup.
var azure = builder.Configuration.GetSection("AzureOpenAI");
var endpoint = azure["Endpoint"];
var apiKey = azure["ApiKey"];
var useAzure = !string.IsNullOrWhiteSpace(endpoint) && !string.IsNullOrWhiteSpace(apiKey);

builder.Services.AddSingleton<InMemoryVectorStore>();
builder.Services.AddSingleton<IVectorStore>(sp => sp.GetRequiredService<InMemoryVectorStore>());
builder.Services.AddSingleton<IDocumentTextExtractor, PdfTextExtractor>();
if (useAzure)
    builder.Services.AddSingleton<IEmbeddingService>(sp =>
        new AzureOpenAiEmbeddingService(new HttpClient(), endpoint!, apiKey!, azure["EmbeddingDeployment"]!));
else
    builder.Services.AddSingleton<IEmbeddingService, LocalHashEmbeddingService>();
builder.Services.AddSingleton<IAnswerService>(_ =>
    new SemanticKernelAnswerService(endpoint, apiKey, azure["ChatDeployment"]));
builder.Services.AddSingleton<RagService>();

// --- JWT auth ---------------------------------------------------------------
var jwtKey = builder.Configuration["Jwt:Key"]!;
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = builder.Configuration["Jwt:Issuer"],
            ValidAudience = builder.Configuration["Jwt:Audience"],
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey)),
        };
    });
builder.Services.AddAuthorization();

// --- API plumbing -------------------------------------------------------------
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddCors(options => options.AddDefaultPolicy(policy =>
    policy.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod()));

var app = builder.Build();
app.UseSwagger();
app.UseSwaggerUI();
app.UseCors();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.MapGet("/health", () => Results.Ok(new { status = "ok", azureOpenAI = useAzure }));
app.Run();
