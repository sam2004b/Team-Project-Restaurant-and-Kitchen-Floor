using System.Collections.Generic;

namespace Restaurant.Api.Models
{
    public class Dish
    {
        public int Id { get; set; }

        public string Name { get; set; } = string.Empty;

        public decimal Price { get; set; }

        public string? Description { get; set; }

        public string Category { get; set; } = string.Empty;

        public bool IsAvailable { get; set; } = true;

        public string? ImageUrl { get; set; }

        // Optional restaurant lunch-pricing rule. Times are restaurant-local.
        public decimal? LunchPrice { get; set; }
        public TimeOnly? LunchStartTime { get; set; }
        public TimeOnly? LunchEndTime { get; set; }
        // ISO weekday numbers: Monday=1 through Sunday=7.
        public int[]? LunchDays { get; set; }

        public ICollection<DishIngredient> Ingredients { get; set; }
            = new List<DishIngredient>();

    }
}
