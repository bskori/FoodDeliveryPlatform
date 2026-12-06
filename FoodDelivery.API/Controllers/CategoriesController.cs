using AutoMapper;
using FoodDelivery.Data.Entities;
using FoodDelivery.Data.Repositories.Interfaces;
using FoodDelivery.Models.DTOs;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace FoodDelivery.API.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class CategoriesController : ControllerBase
    {
        private readonly IGenricRepository<Category> _categoryRepository;
        private readonly IMapper _mapper;

        public CategoriesController(IGenricRepository<Category> categoryRepository, IMapper mapper)
        {
            _categoryRepository = categoryRepository;
            _mapper = mapper;
        }

        [HttpGet]
        public async Task<IActionResult> GetAllCategories(CancellationToken cancellationToken)
        {
            // 1. Get categories from database 
            var categories = await _categoryRepository.GetAllAsync(cancellationToken);

            // 2. Display only active categories
            var activeCategories = categories.Where(category => category.IsActive).ToList();

            // 3. Convert Entities into Dto
            var categoryDtos = _mapper.Map<List<CategoryDto>>(activeCategories);

            return Ok(categoryDtos);
        }
    }
}
