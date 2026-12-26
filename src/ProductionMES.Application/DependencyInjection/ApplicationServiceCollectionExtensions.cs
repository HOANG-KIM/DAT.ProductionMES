using FluentValidation;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ProductionMES.Application.Options;
using ProductionMES.Application.Services.AndonBoard;
using ProductionMES.Application.Services.Auth;
using ProductionMES.Application.Services.BreakWindows;
using ProductionMES.Application.Services.Permissions;
using ProductionMES.Application.Services.Stages;
using ProductionMES.Application.Services.ProductionPlanStages;
using ProductionMES.Application.Services.ProductionPlans;
using ProductionMES.Application.Services.Lines;
using ProductionMES.Application.Services.LineStageSequences;
using ProductionMES.Application.Services.Lots;
using ProductionMES.Application.Services.PackingBoxes;
using ProductionMES.Application.Services.PackingLabelTemplates;
using ProductionMES.Application.Services.PackingModelConfigs;
using ProductionMES.Application.Services.Reports;
using ProductionMES.Application.Services.QrLabels;
using ProductionMES.Application.Services.ReworkUnlocks;
using ProductionMES.Application.Services.Scans;
using ProductionMES.Application.Services.StationApiKeys;
using ProductionMES.Application.Services.Testers;
using ProductionMES.Application.Services.Users;
using ProductionMES.Application.Services.WorkStations;
using ProductionMES.Domain.Entities;

namespace ProductionMES.Application.DependencyInjection;

/// <summary>
/// Đăng ký các service của tầng Application (Service, Validator...) vào DI container.
/// </summary>
public static class ApplicationServiceCollectionExtensions
{
    public static IServiceCollection AddApplicationServices(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddValidatorsFromAssembly(typeof(ApplicationServiceCollectionExtensions).Assembly);

        services.Configure<JwtOptions>(configuration.GetSection(JwtOptions.SectionName));

        services.AddScoped<ILineService, LineService>();
        services.AddScoped<IBreakWindowService, BreakWindowService>();
        services.AddScoped<IStageService, StageService>();
        services.AddScoped<IWorkStationService, WorkStationService>();
        services.AddScoped<IStationApiKeyService, StationApiKeyService>();
        services.AddScoped<IProductionPlanService, ProductionPlanService>();
        services.AddScoped<IProductionPlanStageService, ProductionPlanStageService>();
        services.AddScoped<ILineStageSequenceService, LineStageSequenceService>();
        services.AddScoped<IScanService, ScanService>();
        services.AddScoped<ITesterStationService, TesterStationService>();
        services.AddScoped<ITesterLabelService, TesterLabelService>();
        services.AddScoped<ITesterLogService, TesterLogService>();
        services.AddScoped<ITesterLogDeletionService, TesterLogDeletionService>();
        services.AddScoped<ITesterGoldenService, TesterGoldenService>();
        services.AddScoped<IFirstArticleService, FirstArticleService>();
        services.AddScoped<ITesterLogExportService, TesterLogExportService>();
        services.AddScoped<IQrLabelConfigService, QrLabelConfigService>();
        services.AddScoped<IReworkUnlockService, ReworkUnlockService>();
        services.AddScoped<IAndonBoardService, AndonBoardService>();
        services.AddScoped<IProductionReportService, ProductionReportService>();
        services.AddScoped<ILotReportService, LotReportService>();
        services.AddScoped<ILotReportExportService, LotReportExportService>();
        services.AddScoped<IPackingProgressReportService, PackingProgressReportService>();
        services.AddScoped<IPackingProgressReportExportService, PackingProgressReportExportService>();
        services.AddScoped<ILotService, LotService>();
        services.AddScoped<IPackingModelConfigService, PackingModelConfigService>();
        services.AddScoped<IPackingLabelGenerator, PackingLabelGenerator>();
        services.AddScoped<IPackingLabelTemplateService, PackingLabelTemplateService>();
        services.AddScoped<IPackingBoxService, PackingBoxService>();
        services.AddScoped<IPackingLabelReprintService, PackingLabelReprintService>();

        // US-22: PasswordHasher<TUser> (Microsoft.Extensions.Identity.Core) — không cần cả hệ thống
        // ASP.NET Core Identity đầy đủ, chỉ dùng đúng phần băm/kiểm tra mật khẩu.
        services.AddSingleton<IPasswordHasher<User>, PasswordHasher<User>>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IUserService, UserService>();
        services.AddScoped<IPermissionService, PermissionService>();

        return services;
    }
}
