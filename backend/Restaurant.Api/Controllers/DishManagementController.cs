using Restaurant.Api.Services.Menu;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Restaurant.Api.Data;
using Restaurant.Api.Dtos;
using Restaurant.Api.Models;
using Microsoft.AspNetCore.Authorization;
using Restaurant.Api.Security;

namespace Restaurant.Api.Controllers;

[ApiController]
[Authorize]
[ServiceFilter(typeof(MenuAdminGuard))]
[Route("dishes")]
public sealed class DishManagementController : ControllerBase
{
    private readonly RestaurantDbContext _db;
    private readonly IWebHostEnvironment _environment;
    private readonly IMenuUpdateNotifier _menuNotifier;

    public DishManagementController(
        RestaurantDbContext db,
        IWebHostEnvironment environment,
        IMenuUpdateNotifier menuNotifier)
    {
        _db = db;
        _environment = environment;
        _menuNotifier = menuNotifier;
    }

    /// <summary>
    /// Get all dishes for menu management.
    /// </summary>
    [HttpGet("manage")]
    public async Task<ActionResult<IReadOnlyList<DishDetailsDto>>> GetDishes(
        CancellationToken cancellationToken)
    {
        if (!_environment.IsDevelopment())
            return ManagementDisabled();

        var dishes = await _db.Dishes
            .AsNoTracking()
            .Include(d => d.Ingredients)
            .OrderBy(d => d.Name)
            .ThenBy(d => d.Id)
            .ToListAsync(cancellationToken);

        return Ok(dishes.Select(ToDto).ToArray());
    }

    /// <summary>
    /// Get detailed information about a dish.
    /// </summary>
    [HttpGet("{id:int}")]
    public async Task<ActionResult<DishDetailsDto>> GetDishById(
        int id,
        CancellationToken cancellationToken)
    {
        if (!_environment.IsDevelopment())
            return ManagementDisabled();

        if (id <= 0)
            return BadRequest(new { error = "Invalid dish ID." });

        var dish = await _db.Dishes
            .AsNoTracking()
            .Include(d => d.Ingredients)
            .SingleOrDefaultAsync(
                d => d.Id == id,
                cancellationToken);

        if (dish == null)
            return NotFound(new { error = "Dish not found." });

        return Ok(ToDto(dish));
    }

    /// <summary>
    /// Create a new dish.
    /// </summary>
    [HttpPost]
    public async Task<ActionResult<DishDetailsDto>> CreateDish(
        [FromBody] SaveDishRequest request,
        CancellationToken cancellationToken)
    {
        if (!_environment.IsDevelopment())
            return ManagementDisabled();

        if (!ValidateDishRequest(request))
            return BadRequest(ModelState);

        var dish = new Dish
        {
            Name = request.Name.Trim(),
            Price = request.Price,
            Description = request.Description?.Trim(),
            Category = request.Category.Trim(),
            IsAvailable = request.IsAvailable,
            Ingredients = request.Ingredients
                .Select(name => new DishIngredient
                {
                    Name = name.Trim()
                })
                .ToList()
        };

        _db.Dishes.Add(dish);

        await _db.SaveChangesAsync(cancellationToken);

        await _menuNotifier.NotifyMenuChangedAsync(cancellationToken);

        return CreatedAtAction(
            nameof(GetDishById),
            new { id = dish.Id },
            ToDto(dish));
    }

    /// <summary>
    /// Update an existing dish.
    /// </summary>
    [HttpPut("{id:int}")]
    public async Task<ActionResult<DishDetailsDto>> UpdateDish(
        int id,
        [FromBody] SaveDishRequest request,
        CancellationToken cancellationToken)
    {
        if (!_environment.IsDevelopment())
            return ManagementDisabled();

        if (id <= 0)
            return BadRequest(new { error = "Invalid dish ID." });

        if (!ValidateDishRequest(request))
            return BadRequest(ModelState);

        var dish = await _db.Dishes
            .Include(d => d.Ingredients)
            .SingleOrDefaultAsync(
                d => d.Id == id,
                cancellationToken);

        if (dish == null)
            return NotFound(new { error = "Dish not found." });

        dish.Name = request.Name.Trim();
        dish.Price = request.Price;
        dish.Description = request.Description?.Trim();
        dish.Category = request.Category.Trim();
        dish.IsAvailable = request.IsAvailable;

        // Synchronize the ingredient collection.
        var requestedNames = request.Ingredients
            .Select(name => name.Trim())
            .ToArray();

        var existingNames = dish.Ingredients
            .Select(i => i.Name)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        // Remove ingredients no longer present.
        foreach (var ingredient in dish.Ingredients.ToList())
        {
            if (!requestedNames.Contains(
                ingredient.Name,
                StringComparer.OrdinalIgnoreCase))
            {
                _db.DishIngredients.Remove(ingredient);
            }
        }

        // Add newly provided ingredients.
        foreach (var name in requestedNames)
        {
            if (!existingNames.Contains(name))
            {
                dish.Ingredients.Add(new DishIngredient
                {
                    Name = name
                });
            }
        }

        await _db.SaveChangesAsync(cancellationToken);

        await _menuNotifier.NotifyMenuChangedAsync(cancellationToken);

        // Reload from the database for an accurate response.
        var updated = await _db.Dishes
            .AsNoTracking()
            .Include(d => d.Ingredients)
            .SingleAsync(
                d => d.Id == id,
                cancellationToken);

        return Ok(ToDto(updated));
    }

    /// <summary>Read the optional lunch pricing rule for a dish.</summary>
    [HttpGet("{id:int}/lunch-pricing")]
    public async Task<ActionResult<DishLunchPricingResponse>> GetLunchPricing(
        int id, CancellationToken cancellationToken)
    {
        if (id <= 0)
            return BadRequest(new { error = "Invalid dish ID." });

        var dish = await _db.Dishes.AsNoTracking()
            .SingleOrDefaultAsync(d => d.Id == id, cancellationToken);
        if (dish is null)
            return NotFound(new { error = "Dish not found." });

        return Ok(ToLunchPricingResponse(dish));
    }

    /// <summary>Create/update a lunch rule, or clear it by sending all-null fields.</summary>
    [HttpPut("{id:int}/lunch-pricing")]
    public async Task<ActionResult<DishLunchPricingResponse>> SetLunchPricing(
        int id, [FromBody] DishLunchPricingRequest request,
        CancellationToken cancellationToken)
    {
        if (id <= 0)
            return BadRequest(new { error = "Invalid dish ID." });

        var dish = await _db.Dishes.SingleOrDefaultAsync(
            d => d.Id == id, cancellationToken);
        if (dish is null)
            return NotFound(new { error = "Dish not found." });

        bool clearing = request.LunchPrice is null &&
                        request.LunchStartTime is null &&
                        request.LunchEndTime is null &&
                        request.LunchDays is null;

        if (clearing)
        {
            dish.LunchPrice = null;
            dish.LunchStartTime = null;
            dish.LunchEndTime = null;
            dish.LunchDays = null;
        }
        else
        {
            if (request.LunchPrice is null || request.LunchPrice <= 0m ||
                request.LunchPrice > 99999999.99m ||
                decimal.Round(request.LunchPrice.Value, 2) != request.LunchPrice.Value)
                ModelState.AddModelError("lunchPrice", "Lunch price must be positive and have at most two decimal places.");

            if (request.LunchStartTime is null || request.LunchEndTime is null)
                ModelState.AddModelError("time", "Both lunch start and end times are required.");

            if (request.LunchStartTime.HasValue && request.LunchEndTime.HasValue &&
                request.LunchEndTime.Value <= request.LunchStartTime.Value)
                ModelState.AddModelError("lunchEndTime", "End time must be later than start time; overnight windows are not supported.");

            if (request.LunchDays is null || request.LunchDays.Length == 0)
                ModelState.AddModelError("lunchDays", "Select at least one weekday.");

            if (request.LunchDays is not null &&
                (request.LunchDays.Any(day => day < 1 || day > 7) ||
                 request.LunchDays.Distinct().Count() != request.LunchDays.Length))
                ModelState.AddModelError("lunchDays", "Weekdays must be unique ISO day numbers from 1 (Monday) to 7 (Sunday).");

            if (!ModelState.IsValid)
                return ValidationProblem(ModelState);

            dish.LunchPrice = request.LunchPrice;
            dish.LunchStartTime = request.LunchStartTime;
            dish.LunchEndTime = request.LunchEndTime;
            dish.LunchDays = request.LunchDays!.OrderBy(day => day).ToArray();
        }

        await _db.SaveChangesAsync(cancellationToken);
        await _menuNotifier.NotifyMenuChangedAsync(cancellationToken);
        return Ok(ToLunchPricingResponse(dish));
    }

    private static DishLunchPricingResponse ToLunchPricingResponse(Dish dish) =>
        new(dish.Id, dish.LunchPrice, dish.LunchStartTime,
            dish.LunchEndTime, dish.LunchDays);

    private bool ValidateDishRequest(SaveDishRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
            ModelState.AddModelError(
                "name", "Dish name is required.");

        if (request.Name?.Trim().Length > 150)
            ModelState.AddModelError(
                "name", "Name cannot exceed 150 characters.");

        if (string.IsNullOrWhiteSpace(request.Category))
            ModelState.AddModelError(
                "category", "Category is required.");

        if (request.Category?.Trim().Length > 80)
            ModelState.AddModelError(
                "category", "Category cannot exceed 80 characters.");

        if (request.Description?.Length > 1000)
            ModelState.AddModelError(
                "description", "Description is too long.");

        if (request.Price <= 0 ||
            request.Price > 99999999.99m ||
            decimal.Round(request.Price, 2) != request.Price)
        {
            ModelState.AddModelError(
                "price",
                "Price must be positive, within the database range, " +
                "and have at most two decimal places.");
        }

        if (request.Ingredients == null)
        {
            ModelState.AddModelError(
                "ingredients", "Ingredients cannot be null.");
        }
        else
        {
            if (request.Ingredients.Any(
                name => string.IsNullOrWhiteSpace(name) ||
                        name.Trim().Length > 150))
            {
                ModelState.AddModelError(
                    "ingredients",
                    "Ingredient names must be nonblank and at most " +
                    "150 characters long.");
            }
            else
            {
                var names = request.Ingredients
                    .Select(name => name.Trim())
                    .ToArray();

                if (names.Distinct(
                    StringComparer.OrdinalIgnoreCase).Count()
                    != names.Length)
                {
                    ModelState.AddModelError(
                        "ingredients",
                        "Duplicate ingredients are not allowed.");
                }
            }
        }

        return ModelState.IsValid;
    }

    private ObjectResult ManagementDisabled()
    {
        return StatusCode(
            StatusCodes.Status403Forbidden,
            new
            {
                error = "Dish management is disabled outside " +
                        "Development until administrator " +
                        "authentication is configured."
            });
    }

    private static DishDetailsDto ToDto(Dish dish)
    {
        return new DishDetailsDto(
            dish.Id,
            dish.Name,
            dish.Price,
            dish.Description,
            dish.Category,
            dish.IsAvailable,
            dish.Ingredients
                .OrderBy(i => i.Id)
                .Select(i => i.Name)
                .ToArray())
        {
            ImageUrl = dish.ImageUrl
        };
    }
}