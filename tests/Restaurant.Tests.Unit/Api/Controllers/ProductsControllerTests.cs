using Microsoft.AspNetCore.Mvc;
using Moq;
using Restaurant.Api.Controllers;
using Restaurant.Application.Common.Interfaces;
using Restaurant.Application.Common.Models;
using Restaurant.Application.Features.Catalog;
using Restaurant.Domain.Enums;

namespace Restaurant.Tests.Unit.Api.Controllers;

public sealed class ProductsControllerTests
{
    [Fact]
    public async Task List_returns_ok_with_items()
    {
        var mock = new Mock<IProductService>();
        var page = new PagedResult<ProductListItemDto>
        {
            Items =
            [
                new ProductListItemDto
                {
                    Id = Guid.NewGuid(),
                    Name = "Item",
                    Description = "Test description",
                    UnitPrice = 1m,
                    CostPrice = 0m,
                    ProductTypeId = Guid.NewGuid(),
                    ProductTypeName = "Type",
                    CompositionType = EProductType.Prepared,
                    IsActive = true,
                },
            ],
            TotalCount = 1,
            Page = 1,
            PageSize = 25,
        };
        mock.Setup(s => s.ListAsync(It.IsAny<ListQuery>(), It.IsAny<CancellationToken>())).ReturnsAsync(page);
        var controller = new ProductsController(mock.Object);

        var result = await controller.List(new ListQuery(), CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var body = Assert.IsAssignableFrom<PagedResult<ProductListItemDto>>(ok.Value);
        Assert.Single(body!.Items);
    }

    [Fact]
    public async Task Stock_pdf_returns_the_file()
    {
        var mock = new Mock<IProductService>();
        var bytes = "%PDF"u8.ToArray();
        mock.Setup(s => s.BuildStockPdfAsync(true, It.IsAny<CancellationToken>())).ReturnsAsync(bytes);
        var controller = new ProductsController(mock.Object);

        var result = await controller.DownloadStockPdf(true, CancellationToken.None);

        var file = Assert.IsType<FileContentResult>(result);
        Assert.Equal("application/pdf", file.ContentType);
        Assert.Equal(bytes, file.FileContents);
        Assert.StartsWith("stock-productos-", file.FileDownloadName);
        Assert.EndsWith(".pdf", file.FileDownloadName);
    }

    [Fact]
    public async Task Stock_pdf_refuses_when_the_service_rejects_the_stock_mode()
    {
        var mock = new Mock<IProductService>();
        mock.Setup(s => s.BuildStockPdfAsync(false, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("El stock de productos solo está disponible cuando el control de stock es unidades de producto."));
        var controller = new ProductsController(mock.Object);

        var result = await controller.DownloadStockPdf(false, CancellationToken.None);

        var bad = Assert.IsType<BadRequestObjectResult>(result);
        Assert.NotNull(bad.Value);
    }
}
