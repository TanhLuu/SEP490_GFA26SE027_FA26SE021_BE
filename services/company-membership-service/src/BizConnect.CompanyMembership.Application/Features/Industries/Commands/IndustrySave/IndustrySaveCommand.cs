using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Industries.Commands.IndustrySave;
public sealed record IndustrySaveCommand(Guid? id, IndustryCatalogInput input) : IRequest<Industry>;
