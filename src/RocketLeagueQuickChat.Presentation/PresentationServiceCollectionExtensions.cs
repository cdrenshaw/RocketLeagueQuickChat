using Microsoft.Extensions.DependencyInjection;
using RocketLeagueQuickChat.Presentation.Activity;
using RocketLeagueQuickChat.Presentation.Chats;
using RocketLeagueQuickChat.Presentation.Common;
using RocketLeagueQuickChat.Presentation.Shell;

namespace RocketLeagueQuickChat.Presentation;

public static class PresentationServiceCollectionExtensions
{
    /// <summary>
    /// Registers the view models, one of each, because there is one window. The host registers the Application services, the
    /// <see cref="TimeProvider"/>, logging, and its own <see cref="IUiDispatcher"/>, <see cref="IDialogService"/> and
    /// <see cref="IAppShell"/>. Create them on the UI thread.
    /// </summary>
    public static IServiceCollection AddPresentation(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddSingleton<NoticeViewModel>();
        services.AddSingleton<ServiceCalls>();
        services.AddSingleton<QuickChatOverview>();
        services.AddSingleton<StatusViewModel>();
        services.AddSingleton<FirstRunNoticeViewModel>();
        services.AddSingleton<UndoDeleteViewModel>();
        services.AddSingleton<QuickChatListViewModel>();
        services.AddSingleton<ActivityViewModel>();
        services.AddSingleton<ShellViewModel>();
        return services;
    }
}
