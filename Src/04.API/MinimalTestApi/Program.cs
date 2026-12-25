using ApplicationService;
using FluentValidation;
using Carter;
using Dal;

namespace MinimalTest.Api
{
    public class Program
    {
        public static void Main(string[] args)
        {
            var builder = WebApplication.CreateBuilder(args);

            // Add services to the container.
            builder.Services.AddAuthorization();

            builder.Services.AddApplicationServices();
            builder.Services.AddDalServices(builder.Configuration);

            // Learn more about configuring Swagger/OpenAPI at https://aka.ms/a spnetcore/swashbuckle
            builder.Services.AddEndpointsApiExplorer();
            builder.Services.AddSwaggerGen();

            builder.Services.AddCarter();

            var app = builder.Build();

            // Configure the HTTP request pipeline.
            if (app.Environment.IsDevelopment())
            {
                app.UseSwagger();
                app.UseSwaggerUI();
            }

            app.UseHttpsRedirection();
            app.UseAuthorization();
            app.Use(async (context, next) =>
            {
                try
                {
                    await next(context);
                }
                catch (ValidationException ex) when (!context.Response.HasStarted)
                {
                    var errors = ex.Errors
                        .GroupBy(error => error.PropertyName)
                        .ToDictionary(group => group.Key, group => group.Select(error => error.ErrorMessage).ToArray());
                    await Results.ValidationProblem(errors).ExecuteAsync(context);
                }
            });
            app.MapCarter();
            app.Run();
        }
    }
}
