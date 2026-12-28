using AutoMapper;
using BlogAPI.Application.DTOs;
using BlogAPI.Application.Mappings;
using BlogAPI.Application.Services;
using BlogAPI.Domain.Entities;
using BlogAPI.Domain.Exceptions;
using BlogAPI.Domain.Interfaces;
using BlogAPI.Infrastructure.Services;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace BlogAPI.UnitTests.Application;

public class CategoryServiceTests
{
    private readonly Mock<ICategoryRepository> _categoryRepositoryMock;
    private readonly CategoryService _categoryService;

    public CategoryServiceTests()
    {
        _categoryRepositoryMock = new Mock<ICategoryRepository>();

        var config = new MapperConfiguration(cfg => cfg.AddProfile<PostMappingProfile>());

        _categoryService = new CategoryService(
            _categoryRepositoryMock.Object,
            new NullCacheService(NullLogger<NullCacheService>.Instance),
            new SlugGenerator(Mock.Of<IPostRepository>()),
            config.CreateMapper()
        );
    }

    [Theory]
    [InlineData("Programação", "programacao")]
    [InlineData("Ciência de Dados", "ciencia-de-dados")]
    [InlineData("Front-end & UX", "front-end-ux")]
    public async Task CreateCategoryAsync_WithAccentsOrSymbols_CreatesCategory(string name, string expectedSlug)
    {
        var result = await _categoryService.CreateCategoryAsync(new CreateCategoryDto(name, "Descrição"));

        result.Name.Should().Be(name);
        result.Slug.Should().Be(expectedSlug);
        _categoryRepositoryMock.Verify(r => r.AddAsync(It.IsAny<Category>()), Times.Once);
    }

    [Fact]
    public async Task CreateCategoryAsync_WithSlugInUse_ThrowsException()
    {
        _categoryRepositoryMock
            .Setup(r => r.GetBySlugAsync("programacao"))
            .ReturnsAsync(new Category("Programacao", "programacao"));

        var act = async () => await _categoryService.CreateCategoryAsync(new CreateCategoryDto("Programação", "Descrição"));

        await act.Should().ThrowAsync<DomainException>().WithMessage("Category with slug 'programacao' already exists");
    }
}
