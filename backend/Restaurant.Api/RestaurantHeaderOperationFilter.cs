
using Microsoft.OpenApi.Models;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace Restaurant.Api;

public class RestaurantHeaderOperationFilter : IOperationFilter
{
    public void Apply(
        OpenApiOperation operation,
        OperationFilterContext context)
    {
        operation.Parameters ??= new List<OpenApiParameter>();

        if (operation.Parameters.Any(p =>
            p.In == ParameterLocation.Header &&
            p.Name.Equals(
                "X-Restaurant-Id",
                StringComparison.OrdinalIgnoreCase)))
        {
            return;
        }

        operation.Parameters.Add(new OpenApiParameter
        {
            Name = "X-Restaurant-Id",
            In = ParameterLocation.Header,
            Required = false,
            Description = "Restaurant context ID for restaurant-scoped requests.",
            Schema = new OpenApiSchema
            {
                Type = "integer",
                Format = "int32"
            }
        });
    }
}

