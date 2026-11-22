using BizConnect.B2BNetworking.Application.Abstractions.Messaging;
using MediatR;

namespace BizConnect.B2BNetworking.Application.Features.ProductCategories.Commands.DeleteProductCategory;
public sealed record DeleteProductCategoryCommand(Guid Id, long? ExpectedVersion) : ICommand<Unit>, IPackageExemptRequest;
