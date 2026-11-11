using BizConnect.B2BNetworking.Application.Abstractions.Messaging;

namespace BizConnect.B2BNetworking.Application.Features.ProductCategories.Commands.SaveProductCategory;
public sealed record SaveProductCategoryCommand(Guid? Id, ProductCategoryInput Input) : ICommand<ProductCategoryItem>, IPackageExemptRequest;
