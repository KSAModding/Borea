using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Runtime.CompilerServices;

namespace Borea.App.Localization;

public sealed class LocalizationService : INotifyPropertyChanged
{
    /// <summary>Joins a number and its unit, or "KSA" and its build, so that a wrap never splits them.</summary>
    internal const char NoBreakSpace = '\u00A0';

    private static readonly SupportedCulture English = new("en", "English");
    private static readonly SupportedCulture German = new("de", "Deutsch");
    private static readonly SupportedCulture Pirate = new("en-QP", "Pirate speak");
    private static readonly SupportedCulture SimplifiedChinese = new("zh-Hans", "\u7B80\u4F53\u4E2D\u6587");
    private static readonly IReadOnlyList<SupportedCulture> BuiltCultures = [English, German, Pirate, SimplifiedChinese];

    /// <summary>The languages packaged with the App, without local translation previews.</summary>
    internal static IReadOnlyList<SupportedCulture> BuiltInCultures => BuiltCultures;

    private readonly IReadOnlyList<SupportedCulture> _cultures;

    private SupportedCulture _selectedCulture = English;

    private bool _markUntranslatedTexts;

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>The languages Borea ships, then the cultures that only a translation file brings.</summary>
    public IReadOnlyList<SupportedCulture> SupportedCultures => _cultures;

    public SupportedCulture SelectedCulture
    {
        get => _selectedCulture;
        set
        {
            if (value is null)
                return;

            TrySetCulture(value.Name);
        }
    }

    public string SelectedCultureName => SelectedCulture.Name;

    /// <summary>The files of the Languages folder whose texts show over the built ones.</summary>
    public TranslationFiles TranslationFiles { get; }

    /// <summary>Whether every text that falls back to English shows as "** English text **", so a translator sees what is missing.</summary>
    public bool MarkUntranslatedTexts
    {
        get => _markUntranslatedTexts;
        set
        {
            if (value == _markUntranslatedTexts)
                return;

            _markUntranslatedTexts = value;
            TranslationResourceManager.Current.MarkUntranslatedTexts = value;
            OnPropertyChanged(string.Empty);
        }
    }

    public string NavigationHome => Resources.NavigationHome;

    public string NavigationLibrary => Resources.NavigationLibrary;

    public string NavigationDiscover => Resources.NavigationDiscover;

    public string NavigationSettings => Resources.NavigationSettings;

    public string NavigationTasks => Resources.NavigationTasks;

    public string NavigationSteward => Resources.NavigationSteward;

    public string NavigationBack => Resources.NavigationBack;

    public string TasksEmpty => Resources.TasksEmpty;


    public string TaskIndexRefresh => Resources.TaskIndexRefresh;

    public string FormatTaskInstall(string content)
        => string.Format(CultureInfo.CurrentCulture, Resources.TaskInstallFormat, content);

    public string FormatTaskUpdate(string content)
        => string.Format(CultureInfo.CurrentCulture, Resources.TaskUpdateFormat, content);

    public string TaskUpdateAll => Resources.TaskUpdateAll;

    public string FormatTaskSelfUpdate(string version)
        => string.Format(CultureInfo.CurrentCulture, Resources.TaskSelfUpdateFormat, version);

    public string FormatTaskRemove(string content)
        => string.Format(CultureInfo.CurrentCulture, Resources.TaskRemoveFormat, content);

    public string FormatTaskCreateInstance(string instanceName)
        => string.Format(CultureInfo.CurrentCulture, Resources.TaskCreateInstanceFormat, instanceName);

    public string FormatTaskReplace(string folder)
        => string.Format(CultureInfo.CurrentCulture, Resources.TaskReplaceFormat, folder);

    public string FormatTaskManage(string content)
        => string.Format(CultureInfo.CurrentCulture, Resources.TaskManageFormat, content);

    public string FormatTaskLibraryFolder(string folder)
        => string.Format(CultureInfo.CurrentCulture, Resources.TaskLibraryFolderFormat, folder);

    public string FormatTaskBackupRestore(string name)
        => string.Format(CultureInfo.CurrentCulture, Resources.TaskBackupRestoreFormat, name);

    public string FormatTaskBackupDelete(string name)
        => string.Format(CultureInfo.CurrentCulture, Resources.TaskBackupDeleteFormat, name);

    public string FormatTaskKeepGameBuild(string build)
        => string.Format(CultureInfo.CurrentCulture, Resources.TaskKeepGameBuildFormat, build);

    public string FormatTaskGameBuildWaiting(string build)
        => string.Format(CultureInfo.CurrentCulture, Resources.TaskGameBuildWaitingFormat, build);

    public string TaskWaiting => Resources.TaskWaiting;

    public string TaskRunning => Resources.TaskRunning;

    public string TaskPaused => Resources.TaskPaused;

    public string TaskFinished => Resources.TaskFinished;

    public string TaskStopped => Resources.TaskStopped;

    public string TaskFailed => Resources.TaskFailed;

    public string TaskRetryModMissing => Resources.TaskRetryModMissing;

    public string ToastOpenInstance => Resources.ToastOpenInstance;

    public string FormatToastAdded(string content, string instanceName)
        => string.Format(CultureInfo.CurrentCulture, Resources.ToastAddedFormat, content, instanceName);

    public string FormatToastUpdated(string content, string version, string instanceName)
        => string.Format(CultureInfo.CurrentCulture, Resources.ToastUpdatedFormat, content, version, instanceName);

    /// <summary>"MeasureTools changed to 1.1.10 in Main", for a change of version in either direction.</summary>
    public string FormatToastChanged(string content, string version, string instanceName)
        => string.Format(CultureInfo.CurrentCulture, Resources.ToastChangedFormat, content, version, instanceName);

    public string FormatToastUpdatedAll(int count, string instanceName)
        => count == 1
            ? string.Format(CultureInfo.CurrentCulture, Resources.ToastUpdatedAllOneFormat, instanceName)
            : string.Format(CultureInfo.CurrentCulture, Resources.ToastUpdatedAllFormat, count, instanceName);

    public string FormatToastRemoved(string content, string instanceName)
        => string.Format(CultureInfo.CurrentCulture, Resources.ToastRemovedFormat, content, instanceName);

    public string FormatToastLoaderInstalled(string loader, string version)
        => string.Format(CultureInfo.CurrentCulture, Resources.ToastLoaderInstalledFormat, loader, version);

    public string FormatToastInstanceCreated(string instanceName)
        => string.Format(CultureInfo.CurrentCulture, Resources.ToastInstanceCreatedFormat, instanceName);

    public string FormatToastReplaced(string folder, string instanceName)
        => string.Format(CultureInfo.CurrentCulture, Resources.ToastReplacedFormat, folder, instanceName);

    public string FormatToastManaged(string content, string instanceName)
        => string.Format(CultureInfo.CurrentCulture, Resources.ToastManagedFormat, content, instanceName);

    public string FormatToastLibraryFolderChanged(string folder)
        => string.Format(CultureInfo.CurrentCulture, Resources.ToastLibraryFolderChangedFormat, folder);

    public string FormatToastBackupRestored(string name, string instanceName)
        => string.Format(CultureInfo.CurrentCulture, Resources.ToastBackupRestoredFormat, name, instanceName);

    public string FormatToastBackupDeleted(string name)
        => string.Format(CultureInfo.CurrentCulture, Resources.ToastBackupDeletedFormat, name);

    public string FormatToastGameBuildKept(string build, string instanceName)
        => string.Format(CultureInfo.CurrentCulture, JoinKsaAndBuild(Resources.ToastGameBuildKeptFormat), build, instanceName);

    public string FormatToastGameBuildAdded(string build)
        => string.Format(CultureInfo.CurrentCulture, JoinKsaAndBuild(Resources.ToastGameBuildAddedFormat), build);

    public string FormatToastInstallStopped(string content)
        => string.Format(CultureInfo.CurrentCulture, Resources.ToastInstallStoppedFormat, content);

    public string ToastLibraryFolderStopped => Resources.ToastLibraryFolderStopped;

    public string FormatToastGameBuildKeepStopped(string build)
        => string.Format(CultureInfo.CurrentCulture, JoinKsaAndBuild(Resources.ToastGameBuildKeepStoppedFormat), build);

    public string FormatToastUpdateStopped(string content)
        => string.Format(CultureInfo.CurrentCulture, Resources.ToastUpdateStoppedFormat, content);

    public string FormatToastUpdateAllStopped(string instanceName)
        => string.Format(CultureInfo.CurrentCulture, Resources.ToastUpdateAllStoppedFormat, instanceName);

    public string FormatToastStoppedInstalled(int completed, int total)
        => string.Format(CultureInfo.CurrentCulture, Resources.ToastStoppedInstalledFormat, completed, total);

    public string FormatToastStoppedUpdated(int completed, int total)
        => string.Format(CultureInfo.CurrentCulture, Resources.ToastStoppedUpdatedFormat, completed, total);

    public string ToastIndexRefreshed => Resources.ToastIndexRefreshed;

    public string ToastIndexUpToDate => Resources.ToastIndexUpToDate;

    public string ToastIndexRefreshFailed => Resources.ToastIndexRefreshFailed;

    public string FormatToastInstallFailed(string content)
        => string.Format(CultureInfo.CurrentCulture, Resources.ToastInstallFailedFormat, content);

    public string FormatToastUpdateFailed(string content)
        => string.Format(CultureInfo.CurrentCulture, Resources.ToastUpdateFailedFormat, content);

    public string FormatToastSelfUpdateFailed(string version)
        => string.Format(CultureInfo.CurrentCulture, Resources.ToastSelfUpdateFailedFormat, version);

    public string FormatToastUpdateAllFailed(string instanceName)
        => string.Format(CultureInfo.CurrentCulture, Resources.ToastUpdateAllFailedFormat, instanceName);

    public string FormatToastRemoveFailed(string content)
        => string.Format(CultureInfo.CurrentCulture, Resources.ToastRemoveFailedFormat, content);

    public string FormatToastCreateInstanceFailed(string instanceName)
        => string.Format(CultureInfo.CurrentCulture, Resources.ToastCreateInstanceFailedFormat, instanceName);

    public string FormatToastReplaceFailed(string folder)
        => string.Format(CultureInfo.CurrentCulture, Resources.ToastReplaceFailedFormat, folder);

    public string FormatToastManageFailed(string content)
        => string.Format(CultureInfo.CurrentCulture, Resources.ToastManageFailedFormat, content);

    public string FormatToastLibraryFolderFailed(string folder)
        => string.Format(CultureInfo.CurrentCulture, Resources.ToastLibraryFolderFailedFormat, folder);

    public string FormatToastBackupRestoreFailed(string name)
        => string.Format(CultureInfo.CurrentCulture, Resources.ToastBackupRestoreFailedFormat, name);

    public string FormatToastBackupDeleteFailed(string name)
        => string.Format(CultureInfo.CurrentCulture, Resources.ToastBackupDeleteFailedFormat, name);

    public string FormatToastGameBuildKeepFailed(string build)
        => string.Format(CultureInfo.CurrentCulture, JoinKsaAndBuild(Resources.ToastGameBuildKeepFailedFormat), build);

    public string FormatToastKeepGameBuildCheckFailed(string instanceName)
        => string.Format(CultureInfo.CurrentCulture, Resources.ToastKeepGameBuildCheckFailedFormat, instanceName);

    public string FormatToastUseCurrentGameBuildFailed(string instanceName)
        => string.Format(CultureInfo.CurrentCulture, Resources.ToastUseCurrentGameBuildFailedFormat, instanceName);

    public string FormatToastActivateFailed(string instanceName)
        => string.Format(CultureInfo.CurrentCulture, Resources.ToastActivateFailedFormat, instanceName);

    public string FormatToastDeactivateFailed(string instanceName)
        => string.Format(CultureInfo.CurrentCulture, Resources.ToastDeactivateFailedFormat, instanceName);

    public string FormatToastDeleteFailed(string name)
        => string.Format(CultureInfo.CurrentCulture, Resources.ToastDeleteFailedFormat, name);

    public string FormatToastScreenshotsKeepFailed(string name)
        => string.Format(CultureInfo.CurrentCulture, Resources.ToastScreenshotsKeepFailedFormat, name);

    public string FormatToastScreenshotsKept(int count, string folder)
        => count == 1
            ? string.Format(CultureInfo.CurrentCulture, Resources.ToastScreenshotsKeptOneFormat, folder)
            : string.Format(CultureInfo.CurrentCulture, Resources.ToastScreenshotsKeptFormat, count, folder);

    public string FormatToastDuplicateFailed(string instanceName)
        => string.Format(CultureInfo.CurrentCulture, Resources.ToastDuplicateFailedFormat, instanceName);

    public string FormatToastCreateFailed(string instanceName)
        => string.Format(CultureInfo.CurrentCulture, Resources.ToastCreateFailedFormat, instanceName);

    public string FormatToastRenameFailed(string instanceName)
        => string.Format(CultureInfo.CurrentCulture, Resources.ToastRenameFailedFormat, instanceName);

    public string FormatToastLaunchArgumentsFailed(string instanceName)
        => string.Format(CultureInfo.CurrentCulture, Resources.ToastLaunchArgumentsFailedFormat, instanceName);

    public string FormatToastInstanceLoaderFailed(string instanceName)
        => string.Format(CultureInfo.CurrentCulture, Resources.ToastInstanceLoaderFailedFormat, instanceName);

    public string FormatToastEnableFailed(string content)
        => string.Format(CultureInfo.CurrentCulture, Resources.ToastEnableFailedFormat, content);

    public string FormatToastDisableFailed(string content)
        => string.Format(CultureInfo.CurrentCulture, Resources.ToastDisableFailedFormat, content);

    public string FormatToastPinFailed(string content)
        => string.Format(CultureInfo.CurrentCulture, Resources.ToastPinFailedFormat, content);

    public string FormatToastUnpinFailed(string content)
        => string.Format(CultureInfo.CurrentCulture, Resources.ToastUnpinFailedFormat, content);

    public string FormatToastDetachFailed(string content)
        => string.Format(CultureInfo.CurrentCulture, Resources.ToastDetachFailedFormat, content);

    public string FormatToastAttachFailed(string content)
        => string.Format(CultureInfo.CurrentCulture, Resources.ToastAttachFailedFormat, content);

    public string FormatToastCheckFailed(string folder)
        => string.Format(CultureInfo.CurrentCulture, Resources.ToastCheckFailedFormat, folder);

    public string FormatToastOpenFailed(string target)
        => string.Format(CultureInfo.CurrentCulture, Resources.ToastOpenFailedFormat, target);

    public string ToastImportModListFailed => Resources.ToastImportModListFailed;

    public string FormatToastExportModListFailed(string instanceName)
        => string.Format(CultureInfo.CurrentCulture, Resources.ToastExportModListFailedFormat, instanceName);

    public string FormatToastCopyModListFailed(string instanceName)
        => string.Format(CultureInfo.CurrentCulture, Resources.ToastCopyModListFailedFormat, instanceName);

    public string FormatToastMakePackFailed(string instanceName)
        => string.Format(CultureInfo.CurrentCulture, Resources.ToastMakePackFailedFormat, instanceName);

    public string ToastMakePackNoIndex => Resources.ToastMakePackNoIndex;

    public string FormatToastBackUpFailed(string name)
        => string.Format(CultureInfo.CurrentCulture, Resources.ToastBackUpFailedFormat, name);

    public string FormatToastShareFailed(string name)
        => string.Format(CultureInfo.CurrentCulture, Resources.ToastShareFailedFormat, name);

    public string FormatShareFolderFileMissing(string file)
        => string.Format(CultureInfo.CurrentCulture, Resources.ShareFolderFileMissingFormat, file);

    public string FormatShareFolderNotToml(string file)
        => string.Format(CultureInfo.CurrentCulture, Resources.ShareFolderNotTomlFormat, file);

    public string FormatShareFolderNoName(string file)
        => string.Format(CultureInfo.CurrentCulture, Resources.ShareFolderNoNameFormat, file);

    public string FormatShareFolderNotXml(string file)
        => string.Format(CultureInfo.CurrentCulture, Resources.ShareFolderNotXmlFormat, file);

    public string FormatShareFolderUnknownLayout(string file)
        => string.Format(CultureInfo.CurrentCulture, Resources.ShareFolderUnknownLayoutFormat, file);

    public string ToastBackUpAllFailed => Resources.ToastBackUpAllFailed;

    public string FormatToastCopyFailed(string name)
        => string.Format(CultureInfo.CurrentCulture, Resources.ToastCopyFailedFormat, name);

    public string ToastCopyFromProfileFailed => Resources.ToastCopyFromProfileFailed;

    public string FormatToastFavoriteFailed(string name)
        => string.Format(CultureInfo.CurrentCulture, Resources.ToastFavoriteFailedFormat, name);

    public string ToastFavoritesReadFailed => Resources.ToastFavoritesReadFailed;

    public string PageHomeHeading => Resources.PageHomeHeading;

    public string PageDiscoverHeading => Resources.PageDiscoverHeading;

    public string PageLibraryHeading => Resources.PageLibraryHeading;

    public string SettingsLanguageLabel => Resources.SettingsLanguageLabel;

    public string SettingsMarkUntranslatedTexts => Resources.SettingsMarkUntranslatedTexts;

    public string SettingsMarkUntranslatedTextsHint => Resources.SettingsMarkUntranslatedTextsHint;

    public string SettingsRegionalFormatLabel => Resources.SettingsRegionalFormatLabel;

    public string SettingsThemeLabel => Resources.SettingsThemeLabel;

    public string SettingsGameStartLabel => Resources.SettingsGameStartLabel;

    public string SettingsGameStartHint => Resources.SettingsGameStartHint;

    public string GameStartKeepOpen => Resources.GameStartKeepOpen;

    public string GameStartMinimize => Resources.GameStartMinimize;

    public string GameStartClose => Resources.GameStartClose;

    public string SettingsReopenAfterGame => Resources.SettingsReopenAfterGame;

    public string SettingsUpdatesLabel => Resources.SettingsUpdatesLabel;

    public string SettingsCheckForUpdatesAtStart => Resources.SettingsCheckForUpdatesAtStart;

    public string SettingsUpdateChannelLabel => Resources.SettingsUpdateChannelLabel;

    public string SettingsUpdateChannelHint => Resources.SettingsUpdateChannelHint;

    public string UpdateChannelStable => Resources.UpdateChannelStable;

    public string UpdateChannelTesting => Resources.UpdateChannelTesting;

    public string UpdateChannelDev => Resources.UpdateChannelDev;

    public string SettingsNewsLabel => Resources.SettingsNewsLabel;

    public string SettingsFetchAnnouncements => Resources.SettingsFetchAnnouncements;

    public string SettingsLinksLabel => Resources.SettingsLinksLabel;

    public string SettingsOpenBoreaLinks => Resources.SettingsOpenBoreaLinks;

    public string SettingsOpenBoreaLinksHint => Resources.SettingsOpenBoreaLinksHint;

    public string SettingsReleaseChannelLabel => Resources.SettingsReleaseChannelLabel;

    public string SettingsReleaseChannelHint => Resources.SettingsReleaseChannelHint;

    public string SettingsImagesLabel => Resources.SettingsImagesLabel;

    public string SettingsLoadImagesFromAuthorHosts => Resources.SettingsLoadImagesFromAuthorHosts;

    public string SettingsLoadImagesFromAuthorHostsHint => Resources.SettingsLoadImagesFromAuthorHostsHint;

    public string SettingsLibraryFolderLabel => Resources.SettingsLibraryFolderLabel;

    public string SettingsLibraryFolderHint => Resources.SettingsLibraryFolderHint;

    public string SettingsLibraryFolderUseDefault => Resources.SettingsLibraryFolderUseDefault;

    public string SettingsLibraryFolderMove => Resources.SettingsLibraryFolderMove;

    public string SettingsLibraryFolderMoveToolTip => Resources.SettingsLibraryFolderMoveToolTip;

    public string SettingsLibraryFolderOpenToolTip => Resources.SettingsLibraryFolderOpenToolTip;

    public string SettingsLibraryFolderPickerTitle => Resources.SettingsLibraryFolderPickerTitle;

    public string SettingsBackupRetentionLabel => Resources.SettingsBackupRetentionLabel;

    public string SettingsBackupRetentionHint => Resources.SettingsBackupRetentionHint;

    public string BackupRetentionOff => Resources.BackupRetentionOff;

    public string FormatBackupRetentionDays(int days)
        => string.Format(CultureInfo.CurrentCulture, Resources.BackupRetentionDaysFormat, days);

    public string SettingsSharedModStore => Resources.SettingsSharedModStore;

    public string SettingsSharedModStoreHint => Resources.SettingsSharedModStoreHint;

    public string SharedModStoreTurningOff => Resources.SharedModStoreTurningOff;

    public string SharedModStoreWaitForTask => Resources.SharedModStoreWaitForTask;

    public string SharedModStoreGameRunning => Resources.SharedModStoreGameRunning;

    public string SharedModStoreBoreaRunning => Resources.SharedModStoreBoreaRunning;

    public string FormatSharedModStoreFailed(string reason)
        => string.Format(CultureInfo.CurrentCulture, Resources.SharedModStoreFailedFormat, reason);

    public string FormatSharedModStoreBreakOutFailed(string reason)
        => string.Format(CultureInfo.CurrentCulture, Resources.SharedModStoreBreakOutFailedFormat, reason);

    public string FormatSharedModStoreBrokenOut(string modName)
        => string.Format(CultureInfo.CurrentCulture, Resources.SharedModStoreBrokenOutFormat, modName);

    public string SettingsGitHubLabel => Resources.SettingsGitHubLabel;

    public string SettingsGitHubHint => Resources.SettingsGitHubHint;

    public string SettingsGitHubSignIn => Resources.SettingsGitHubSignIn;

    public string FormatSettingsGitHubSignedInAs(string login)
        => string.Format(CultureInfo.CurrentCulture, Resources.SettingsGitHubSignedInAsFormat, login);

    public string SettingsGitHubSteward => Resources.SettingsGitHubSteward;

    public string SettingsGitHubStewardTools => Resources.SettingsGitHubStewardTools;

    public string StewardHeading => Resources.StewardHeading;

    public string StewardTabQueue => Resources.StewardTabQueue;

    public string FormatStewardTabQueueCount(string count)
        => string.Format(CultureInfo.CurrentCulture, Resources.StewardTabQueueCountFormat, count);

    public string StewardQueueHint => Resources.StewardQueueHint;

    public string StewardQueueAllOpen => Resources.StewardQueueAllOpen;

    public string StewardQueueScope => Resources.StewardQueueScope;

    public string StewardQueueScopeContent => Resources.StewardQueueScopeContent;

    public string StewardQueueScopeOther => Resources.StewardQueueScopeOther;

    public string StewardQueueScopeAll => Resources.StewardQueueScopeAll;

    public string StewardQueueLoading => Resources.StewardQueueLoading;

    public string StewardQueueEmpty => Resources.StewardQueueEmpty;

    public string StewardQueueEmptyAllOpen => Resources.StewardQueueEmptyAllOpen;

    public string FormatStewardQueueBy(string author, string age)
        => string.Format(CultureInfo.CurrentCulture, Resources.StewardQueueByFormat, author, age);

    public string StewardQueueWaiting => Resources.StewardQueueWaiting;

    public string StewardQueueDraft => Resources.StewardQueueDraft;

    public string StewardQueueKindListing => Resources.StewardQueueKindListing;

    public string StewardQueueKindPack => Resources.StewardQueueKindPack;

    public string StewardQueueKindVehicle => Resources.StewardQueueKindVehicle;

    public string StewardQueueKindSave => Resources.StewardQueueKindSave;

    public string StewardQueueKindRelease => Resources.StewardQueueKindRelease;

    public string StewardQueueKindAmendment => Resources.StewardQueueKindAmendment;

    public string StewardQueueKindOwnerRecord => Resources.StewardQueueKindOwnerRecord;

    public string StewardQueueKindIndexStatus => Resources.StewardQueueKindIndexStatus;

    public string StewardQueueKindTagVocabulary => Resources.StewardQueueKindTagVocabulary;

    public string StewardQueueOtherFiles => Resources.StewardQueueOtherFiles;

    public string StewardQueueNoVerdict => Resources.StewardQueueNoVerdict;

    public string FormatStewardQueueFailed(string repository, string reason)
        => string.Format(CultureInfo.CurrentCulture, Resources.StewardQueueFailedFormat, repository, reason);

    public string StewardQueueForbidden => Resources.StewardQueueForbidden;

    public string StewardQueueNotFound => Resources.StewardQueueNotFound;

    public string StewardReviewLoading => Resources.StewardReviewLoading;

    public string StewardReviewNotFound => Resources.StewardReviewNotFound;

    public string FormatStewardReviewFrom(string repository)
        => string.Format(CultureInfo.CurrentCulture, Resources.StewardReviewFromFormat, repository);

    public string StewardReviewFromGone => Resources.StewardReviewFromGone;

    public string StewardReviewClosed => Resources.StewardReviewClosed;

    public string StewardReviewMerged => Resources.StewardReviewMerged;

    public string StewardReviewOpenOnGitHub => Resources.StewardReviewOpenOnGitHub;

    public string FormatStewardReviewCommit(string commit)
        => string.Format(CultureInfo.CurrentCulture, Resources.StewardReviewCommitFormat, commit);

    public string FormatStewardReviewValidate(string state)
        => string.Format(CultureInfo.CurrentCulture, Resources.StewardReviewValidateFormat, state);

    public string StewardReviewValidateSuccess => Resources.StewardReviewValidateSuccess;

    public string StewardReviewValidateFailure => Resources.StewardReviewValidateFailure;

    public string StewardReviewValidateError => Resources.StewardReviewValidateError;

    public string StewardReviewValidatePending => Resources.StewardReviewValidatePending;

    public string StewardReviewValidateMissing => Resources.StewardReviewValidateMissing;

    public string StewardReviewValidateUnknown => Resources.StewardReviewValidateUnknown;

    public string FormatStewardReviewValidateUnreadable(string reason)
        => string.Format(CultureInfo.CurrentCulture, Resources.StewardReviewValidateUnreadableFormat, reason);

    public string StewardReviewCommitNotFound => Resources.StewardReviewCommitNotFound;

    public string StewardReviewValidateDetails => Resources.StewardReviewValidateDetails;

    public string StewardReviewRunChecks => Resources.StewardReviewRunChecks;

    public string StewardReviewRunChecksHint => Resources.StewardReviewRunChecksHint;

    public string StewardReviewVerdict => Resources.StewardReviewVerdict;

    public string StewardReviewDocuments => Resources.StewardReviewDocuments;

    public string StewardReviewNotText => Resources.StewardReviewNotText;

    public string FormatStewardReviewParseError(string error)
        => string.Format(CultureInfo.CurrentCulture, Resources.StewardReviewParseErrorFormat, error);

    public string StewardReviewNewestRelease => Resources.StewardReviewNewestRelease;

    public string FormatStewardReviewNewestRelease(string version, string folder)
        => string.Format(CultureInfo.CurrentCulture, Resources.StewardReviewNewestReleaseFormat, version, folder);

    public string FormatStewardReviewNewestReleaseNoFolder(string version)
        => string.Format(CultureInfo.CurrentCulture, Resources.StewardReviewNewestReleaseNoFolderFormat, version);

    public string StewardReviewNoRelease => Resources.StewardReviewNoRelease;

    public string FormatStewardReviewReleaseUnreadable(string error)
        => string.Format(CultureInfo.CurrentCulture, Resources.StewardReviewReleaseUnreadableFormat, error);

    public string StewardReviewOwnership => Resources.StewardReviewOwnership;

    public string FormatStewardReviewOwnershipVerified(string login)
        => string.Format(CultureInfo.CurrentCulture, Resources.StewardReviewOwnershipVerifiedFormat, login);

    public string FormatStewardReviewOwnershipMissing(string login)
        => string.Format(CultureInfo.CurrentCulture, Resources.StewardReviewOwnershipMissingFormat, login);

    public string FormatStewardReviewOwnershipUnknown(string login)
        => string.Format(CultureInfo.CurrentCulture, Resources.StewardReviewOwnershipUnknownFormat, login);

    public string StewardReviewOwnershipNoAuthor => Resources.StewardReviewOwnershipNoAuthor;

    public string FormatStewardReviewProofOwner(string login, string repository)
        => string.Format(CultureInfo.CurrentCulture, Resources.StewardReviewProofOwnerFormat, login, repository);

    public string FormatStewardReviewProofMarker(string login, string repository)
        => string.Format(CultureInfo.CurrentCulture, Resources.StewardReviewProofMarkerFormat, login, repository);

    public string FormatStewardReviewProofNone(string login, string repository, string topic)
        => string.Format(CultureInfo.CurrentCulture, Resources.StewardReviewProofNoneFormat, login, repository, topic);

    public string StewardReviewProofNoHost => Resources.StewardReviewProofNoHost;

    public string FormatStewardReviewProofFork(string login, string repository, string topic)
        => string.Format(CultureInfo.CurrentCulture, Resources.StewardReviewProofForkFormat, login, repository, topic);

    public string FormatStewardReviewProofRenamed(string repository, string renamedTo)
        => string.Format(CultureInfo.CurrentCulture, Resources.StewardReviewProofRenamedFormat, repository, renamedTo);

    public string FormatStewardReviewProofSpaceDockLink(string mod)
        => string.Format(CultureInfo.CurrentCulture, Resources.StewardReviewProofSpaceDockLinkFormat, mod);

    public string StewardReviewOwnerRecords => Resources.StewardReviewOwnerRecords;

    public string StewardOwnerRecordFirstClaim => Resources.StewardOwnerRecordFirstClaim;

    public string FormatStewardOwnerRecordBefore(string login, string id)
        => string.Format(CultureInfo.CurrentCulture, Resources.StewardOwnerRecordBeforeFormat, login, id);

    public string StewardOwnerRecordNoneBefore => Resources.StewardOwnerRecordNoneBefore;

    public string StewardOwnerRecordUnreadableBefore => Resources.StewardOwnerRecordUnreadableBefore;

    public string FormatStewardOwnerRecordAfter(string login, string id)
        => string.Format(CultureInfo.CurrentCulture, Resources.StewardOwnerRecordAfterFormat, login, id);

    public string StewardOwnerRecordRemoved => Resources.StewardOwnerRecordRemoved;

    public string StewardOwnerRecordUnreadableAfter => Resources.StewardOwnerRecordUnreadableAfter;

    public string FormatStewardOwnerAccountSame(string id, string login)
        => string.Format(CultureInfo.CurrentCulture, Resources.StewardOwnerAccountSameFormat, id, login);

    public string FormatStewardOwnerAccountOtherLogin(string id, string login, string recorded)
        => string.Format(CultureInfo.CurrentCulture, Resources.StewardOwnerAccountOtherLoginFormat, id, login, recorded);

    public string FormatStewardOwnerAccountGone(string id)
        => string.Format(CultureInfo.CurrentCulture, Resources.StewardOwnerAccountGoneFormat, id);

    public string FormatStewardOwnerAccountUnknown(string id)
        => string.Format(CultureInfo.CurrentCulture, Resources.StewardOwnerAccountUnknownFormat, id);

    public string FormatStewardReviewFiles(string count)
        => string.Format(CultureInfo.CurrentCulture, Resources.StewardReviewFilesFormat, count);

    public string StewardReviewFileAdded => Resources.StewardReviewFileAdded;

    public string StewardReviewFileModified => Resources.StewardReviewFileModified;

    public string StewardReviewFileRemoved => Resources.StewardReviewFileRemoved;

    public string FormatStewardReviewFileRenamed(string previousPath)
        => string.Format(CultureInfo.CurrentCulture, Resources.StewardReviewFileRenamedFormat, previousPath);

    public string StewardReviewNoPatch => Resources.StewardReviewNoPatch;

    public string StewardActionApprove => Resources.StewardActionApprove;

    public string StewardActionRequestChanges => Resources.StewardActionRequestChanges;

    public string StewardActionComment => Resources.StewardActionComment;

    public string StewardActionMerge => Resources.StewardActionMerge;

    public string StewardActionClose => Resources.StewardActionClose;

    public string FormatStewardActionApproveTitle(string pullRequest)
        => string.Format(CultureInfo.CurrentCulture, Resources.StewardActionApproveTitleFormat, pullRequest);

    public string FormatStewardActionRequestChangesTitle(string pullRequest)
        => string.Format(CultureInfo.CurrentCulture, Resources.StewardActionRequestChangesTitleFormat, pullRequest);

    public string FormatStewardActionCommentTitle(string pullRequest)
        => string.Format(CultureInfo.CurrentCulture, Resources.StewardActionCommentTitleFormat, pullRequest);

    public string FormatStewardActionMergeTitle(string pullRequest)
        => string.Format(CultureInfo.CurrentCulture, Resources.StewardActionMergeTitleFormat, pullRequest);

    public string FormatStewardActionCloseTitle(string pullRequest)
        => string.Format(CultureInfo.CurrentCulture, Resources.StewardActionCloseTitleFormat, pullRequest);

    public string FormatStewardActionApproveEffect(string commit)
        => string.Format(CultureInfo.CurrentCulture, Resources.StewardActionApproveEffectFormat, commit);

    public string FormatStewardActionRequestChangesEffect(string commit)
        => string.Format(CultureInfo.CurrentCulture, Resources.StewardActionRequestChangesEffectFormat, commit);

    public string FormatStewardActionCommentEffect(string commit)
        => string.Format(CultureInfo.CurrentCulture, Resources.StewardActionCommentEffectFormat, commit);

    public string FormatStewardActionMergeEffect(string commit, string baseBranch)
        => string.Format(CultureInfo.CurrentCulture, Resources.StewardActionMergeEffectFormat, commit, baseBranch);

    public string StewardActionCloseEffect => Resources.StewardActionCloseEffect;

    public string StewardActionText => Resources.StewardActionText;

    public string StewardActionTextRequired => Resources.StewardActionTextRequired;

    public string StewardActionTextOptional => Resources.StewardActionTextOptional;

    public string StewardActionSending => Resources.StewardActionSending;

    public string StewardActionReviewed => Resources.StewardActionReviewed;

    public string StewardActionMerged => Resources.StewardActionMerged;

    public string StewardActionClosed => Resources.StewardActionClosed;

    public string StewardActionSkipReview => Resources.StewardActionSkipReview;

    public string StewardActionMergeWithoutReview => Resources.StewardActionMergeWithoutReview;

    public string StewardActionOwnWarning => Resources.StewardActionOwnWarning;

    public string StewardActionChanged => Resources.StewardActionChanged;

    public string StewardActionNotOpen => Resources.StewardActionNotOpen;

    public string StewardMergeNeedsValidate => Resources.StewardMergeNeedsValidate;

    public string StewardMergeNeedsVerdict => Resources.StewardMergeNeedsVerdict;

    public string StewardMergeDraft => Resources.StewardMergeDraft;

    public string StewardTabReports => Resources.StewardTabReports;

    public string StewardReportsHint => Resources.StewardReportsHint;

    public string StewardReportsWriteHint => Resources.StewardReportsWriteHint;

    public string StewardReportsGitHubHint => Resources.StewardReportsGitHubHint;

    public string StewardReportsLoading => Resources.StewardReportsLoading;

    public string StewardReportsEmpty => Resources.StewardReportsEmpty;

    public string StewardReportTakedown => Resources.StewardReportTakedown;

    public string StewardReportDispute => Resources.StewardReportDispute;

    public string FormatStewardReportBy(string author, string age)
        => string.Format(CultureInfo.CurrentCulture, Resources.StewardReportByFormat, author, age);

    public string FormatStewardReportUnreadableId(string text)
        => string.Format(CultureInfo.CurrentCulture, Resources.StewardReportUnreadableIdFormat, text);

    public string FormatStewardReportMissing(string section)
        => string.Format(CultureInfo.CurrentCulture, Resources.StewardReportMissingFormat, section);

    public string StewardReportGround => Resources.StewardReportGround;

    public string StewardReportWhatIsWrong => Resources.StewardReportWhatIsWrong;

    public string StewardReportReporter => Resources.StewardReportReporter;

    public string StewardReportDisputed => Resources.StewardReportDisputed;

    public string StewardReportForums => Resources.StewardReportForums;

    public string StewardReportClaim => Resources.StewardReportClaim;

    public string StewardReportOtherParty => Resources.StewardReportOtherParty;

    public string StewardReportOpenForums => Resources.StewardReportOpenForums;

    public string StewardReportAnswer => Resources.StewardReportAnswer;

    public string StewardReporterWarning => Resources.StewardReporterWarning;

    public string FormatStewardReportCloses(string number)
        => string.Format(CultureInfo.CurrentCulture, Resources.StewardReportClosesFormat, number);

    public string FormatStewardReportStaysOpen(string number)
        => string.Format(CultureInfo.CurrentCulture, Resources.StewardReportStaysOpenFormat, number);

    public string StewardReportsShowClosed => Resources.StewardReportsShowClosed;

    public string StewardReportsClosedEmpty => Resources.StewardReportsClosedEmpty;

    public string FormatStewardReportClosedCompleted(string age)
        => string.Format(CultureInfo.CurrentCulture, Resources.StewardReportClosedCompletedFormat, age);

    public string FormatStewardReportClosedNotPlanned(string age)
        => string.Format(CultureInfo.CurrentCulture, Resources.StewardReportClosedNotPlannedFormat, age);

    public string FormatStewardReportClosed(string age)
        => string.Format(CultureInfo.CurrentCulture, Resources.StewardReportClosedFormat, age);

    public string StewardReportCloseCompleted => Resources.StewardReportCloseCompleted;

    public string StewardReportCloseNotPlanned => Resources.StewardReportCloseNotPlanned;

    public string StewardReportReopen => Resources.StewardReportReopen;

    public string FormatStewardReportCloseCompletedTitle(string report)
        => string.Format(CultureInfo.CurrentCulture, Resources.StewardReportCloseCompletedTitleFormat, report);

    public string FormatStewardReportCloseNotPlannedTitle(string report)
        => string.Format(CultureInfo.CurrentCulture, Resources.StewardReportCloseNotPlannedTitleFormat, report);

    public string FormatStewardReportReopenTitle(string report)
        => string.Format(CultureInfo.CurrentCulture, Resources.StewardReportReopenTitleFormat, report);

    public string StewardReportCommentEffect => Resources.StewardReportCommentEffect;

    public string StewardReportCloseCompletedEffect => Resources.StewardReportCloseCompletedEffect;

    public string StewardReportCloseNotPlannedEffect => Resources.StewardReportCloseNotPlannedEffect;

    public string StewardReportReopenEffect => Resources.StewardReportReopenEffect;

    public string StewardReportTextHint => Resources.StewardReportTextHint;

    public string StewardReportCommented => Resources.StewardReportCommented;

    public string StewardReportClosed => Resources.StewardReportClosed;

    public string StewardReportReopened => Resources.StewardReportReopened;

    public string StewardReportRefusedClosed => Resources.StewardReportRefusedClosed;

    public string StewardReportRefusedOpen => Resources.StewardReportRefusedOpen;

    public string StewardReportNotFound => Resources.StewardReportNotFound;

    public string StewardReportNoIssuesPermission => Resources.StewardReportNoIssuesPermission;

    public string StewardReportLeavePack => Resources.StewardReportLeavePack;

    public string FormatStewardLeavePackTitle(string pack)
        => string.Format(CultureInfo.CurrentCulture, Resources.StewardLeavePackTitleFormat, pack);

    public string FormatStewardLeaveTitle(string pack, string mod)
        => string.Format(CultureInfo.CurrentCulture, Resources.StewardLeaveTitleFormat, pack, mod);

    public string StewardLeaveEffect => Resources.StewardLeaveEffect;

    public string StewardLeaveMod => Resources.StewardLeaveMod;

    public string StewardLeaveChooseMod => Resources.StewardLeaveChooseMod;

    public string FormatStewardLeaveVersions(string versions)
        => string.Format(CultureInfo.CurrentCulture, Resources.StewardLeaveVersionsFormat, versions);

    public string FormatStewardLeaveRetracted(string versions)
        => string.Format(CultureInfo.CurrentCulture, Resources.StewardLeaveRetractedFormat, versions);

    public string FormatStewardLeaveReporterOwns(string reporter, string mod)
        => string.Format(CultureInfo.CurrentCulture, Resources.StewardLeaveReporterOwnsFormat, reporter, mod);

    public string FormatStewardLeaveReporterUnproven(string reporter, string mod)
        => string.Format(CultureInfo.CurrentCulture, Resources.StewardLeaveReporterUnprovenFormat, reporter, mod);

    public string FormatStewardLeaveConfirm(string reporter, string mod)
        => string.Format(CultureInfo.CurrentCulture, Resources.StewardLeaveConfirmFormat, reporter, mod);

    public string StewardTabWatcher => Resources.StewardTabWatcher;

    public string StewardWatcherHint => Resources.StewardWatcherHint;

    public string StewardWatcherBackfill => Resources.StewardWatcherBackfill;

    public string StewardWatcherWorkflow => Resources.StewardWatcherWorkflow;

    public string StewardWatcherLoading => Resources.StewardWatcherLoading;

    public string StewardWatcherTicking => Resources.StewardWatcherTicking;

    public string StewardWatcherNotTicking => Resources.StewardWatcherNotTicking;

    public string StewardWatcherListings => Resources.StewardWatcherListings;

    public string StewardWatcherListingsEmpty => Resources.StewardWatcherListingsEmpty;

    public string StewardWatcherNoListing => Resources.StewardWatcherNoListing;

    public string StewardWatcherUnknownListing => Resources.StewardWatcherUnknownListing;

    public string FormatStewardWatcherUpdated(string age)
        => string.Format(CultureInfo.CurrentCulture, Resources.StewardWatcherUpdatedFormat, age);

    public string FormatStewardWatcherFailed(string repository, string reason)
        => string.Format(CultureInfo.CurrentCulture, Resources.StewardWatcherFailedFormat, repository, reason);

    public string StewardWatcherForbidden => Resources.StewardWatcherForbidden;

    public string StewardWatcherGone => Resources.StewardWatcherGone;

    public string StewardWatcherGoneHint => Resources.StewardWatcherGoneHint;

    public string StewardWatcherGoneEmpty => Resources.StewardWatcherGoneEmpty;

    public string FormatStewardWatcherGoneFailed(string reason)
        => string.Format(CultureInfo.CurrentCulture, Resources.StewardWatcherGoneFailedFormat, reason);

    public string StewardTabStatistics => Resources.StewardTabStatistics;

    public string StewardStatisticsHint => Resources.StewardStatisticsHint;

    public string StewardStatisticsLoading => Resources.StewardStatisticsLoading;

    public string StewardStatisticsTotalListings => Resources.StewardStatisticsTotalListings;

    public string StewardStatisticsModsNotBlocked => Resources.StewardStatisticsModsNotBlocked;

    public string StewardStatisticsUpkeepListings => Resources.StewardStatisticsUpkeepListings;

    public string StewardStatisticsTotalDownloads => Resources.StewardStatisticsTotalDownloads;

    public string StewardStatisticsCurrentBuild => Resources.StewardStatisticsCurrentBuild;

    public string StewardStatisticsNoBuild => Resources.StewardStatisticsNoBuild;

    public string StewardStatisticsNoMods => Resources.StewardStatisticsNoMods;

    public string StewardStatisticsNothing => Resources.StewardStatisticsNothing;

    public string FormatStewardStatisticsNotBlocked(string notBlocked, string total, string build)
        => string.Format(CultureInfo.CurrentCulture, Resources.StewardStatisticsNotBlockedFormat, notBlocked, total, build);

    public string StewardStatisticsNotBlocked => Resources.StewardStatisticsNotBlocked;

    public string StewardStatisticsBlocked => Resources.StewardStatisticsBlocked;

    public string StewardStatisticsBlockedMods => Resources.StewardStatisticsBlockedMods;

    public string StewardStatisticsDependencies => Resources.StewardStatisticsDependencies;

    public string StewardStatisticsMostDependencies => Resources.StewardStatisticsMostDependencies;

    public string StewardStatisticsMostDependedOn => Resources.StewardStatisticsMostDependedOn;

    public string StewardStatisticsRequired => Resources.StewardStatisticsRequired;

    public string StewardStatisticsOptional => Resources.StewardStatisticsOptional;

    public string StewardStatisticsUpkeep => Resources.StewardStatisticsUpkeep;

    public string StewardStatisticsListing => Resources.StewardStatisticsListing;

    public string StewardStatisticsUpkeepEmpty => Resources.StewardStatisticsUpkeepEmpty;

    public string StewardStatisticsNoCurrentRelease => Resources.StewardStatisticsNoCurrentRelease;

    public string StewardStatisticsPackNoCurrentFit => Resources.StewardStatisticsPackNoCurrentFit;

    public string StewardStatisticsPackOutsideBounds => Resources.StewardStatisticsPackOutsideBounds;

    public string FormatStewardStatisticsPackUnfitPins(string pins)
        => string.Format(CultureInfo.CurrentCulture, Resources.StewardStatisticsPackUnfitPinsFormat, pins);

    public string FormatStewardStatisticsNoUpdate(string days)
        => string.Format(CultureInfo.CurrentCulture, Resources.StewardStatisticsNoUpdateFormat, days);

    public string StewardStatisticsNoImage => Resources.StewardStatisticsNoImage;

    public string StewardStatisticsNoForumsThread => Resources.StewardStatisticsNoForumsThread;

    public string FormatStewardStatisticsShowAll(string count)
        => string.Format(CultureInfo.CurrentCulture, Resources.StewardStatisticsShowAllFormat, count);

    public string StewardStatisticsShowFewer => Resources.StewardStatisticsShowFewer;

    public string StewardStatisticsOverview => Resources.StewardStatisticsOverview;

    public string StewardStatisticsTypes => Resources.StewardStatisticsTypes;

    public string StewardStatisticsTags => Resources.StewardStatisticsTags;

    public string StewardStatisticsLicenses => Resources.StewardStatisticsLicenses;

    public string StewardStatisticsReleaseHosts => Resources.StewardStatisticsReleaseHosts;

    public string StewardStatisticsMostDownloaded => Resources.StewardStatisticsMostDownloaded;

    public string StewardTabStatus => Resources.StewardTabStatus;

    public string StewardStatusHint => Resources.StewardStatusHint;

    public string StewardStatusLoading => Resources.StewardStatusLoading;

    public string StewardStatusEmpty => Resources.StewardStatusEmpty;

    public string StewardStatusPullRequests => Resources.StewardStatusPullRequests;

    public string StewardStatusConflict => Resources.StewardStatusConflict;

    public string FormatStewardPullRequestBy(string number, string title, string author)
        => string.Format(CultureInfo.CurrentCulture, Resources.StewardPullRequestByFormat, number, title, author);

    public string StewardStateDelisted => Resources.StewardStateDelisted;

    public string StewardStateDisputed => Resources.StewardStateDisputed;

    public string StewardStateRetracted => Resources.StewardStateRetracted;

    public string FormatStewardVersion(string version)
        => string.Format(CultureInfo.CurrentCulture, Resources.StewardVersionFormat, version);

    public string FormatStewardSince(string date)
        => string.Format(CultureInfo.CurrentCulture, Resources.StewardSinceFormat, date);

    public string StewardLift => Resources.StewardLift;

    public string StewardDispute => Resources.StewardDispute;

    public string StewardDelist => Resources.StewardDelist;

    public string StewardRetract => Resources.StewardRetract;

    public string FormatStewardDisputeTitle(string id)
        => string.Format(CultureInfo.CurrentCulture, Resources.StewardDisputeTitleFormat, id);

    public string FormatStewardDelistTitle(string id)
        => string.Format(CultureInfo.CurrentCulture, Resources.StewardDelistTitleFormat, id);

    public string FormatStewardRetractTitle(string id, string version)
        => string.Format(CultureInfo.CurrentCulture, Resources.StewardRetractTitleFormat, id, version);

    public string FormatStewardLiftTitle(string id)
        => string.Format(CultureInfo.CurrentCulture, Resources.StewardLiftTitleFormat, id);

    public string StewardDisputeEffect => Resources.StewardDisputeEffect;

    public string StewardDelistEffect => Resources.StewardDelistEffect;

    public string StewardRetractEffect => Resources.StewardRetractEffect;

    public string FormatStewardLiftEffect(string state)
        => string.Format(CultureInfo.CurrentCulture, Resources.StewardLiftEffectFormat, state);

    public string StewardPullRequestExplanation => Resources.StewardPullRequestExplanation;

    public string StewardReason => Resources.StewardReason;

    public string StewardReasonHint => Resources.StewardReasonHint;

    public string StewardLiftReasonHint => Resources.StewardLiftReasonHint;

    public string StewardChecking => Resources.StewardChecking;

    public string FormatStewardOpenPullRequests(string numbers)
        => string.Format(CultureInfo.CurrentCulture, Resources.StewardOpenPullRequestsFormat, numbers);

    public string StewardOpenPullRequestsUnknown => Resources.StewardOpenPullRequestsUnknown;

    public string FormatStewardReusesPullRequest(string number)
        => string.Format(CultureInfo.CurrentCulture, Resources.StewardReusesPullRequestFormat, number);

    public string StewardOwnerWarning => Resources.StewardOwnerWarning;

    public string StewardOwnerOwnRequest => Resources.StewardOwnerOwnRequest;

    public string FormatStewardMention(string logins)
        => string.Format(CultureInfo.CurrentCulture, Resources.StewardMentionFormat, logins);

    public string StewardOpening => Resources.StewardOpening;

    public string FormatStewardOpened(string number)
        => string.Format(CultureInfo.CurrentCulture, Resources.StewardOpenedFormat, number);

    public string FormatStewardAddedToPullRequest(string number)
        => string.Format(CultureInfo.CurrentCulture, Resources.StewardAddedToPullRequestFormat, number);

    public string StewardRefusedInvalidReason => Resources.StewardRefusedInvalidReason;

    public string StewardRefusedMissingVersion => Resources.StewardRefusedMissingVersion;

    public string FormatStewardRefusedDuplicate(string id)
        => string.Format(CultureInfo.CurrentCulture, Resources.StewardRefusedDuplicateFormat, id);

    public string FormatStewardRefusedUnknownId(string id)
        => string.Format(CultureInfo.CurrentCulture, Resources.StewardRefusedUnknownIdFormat, id);

    public string FormatStewardRefusedNotAPack(string id)
        => string.Format(CultureInfo.CurrentCulture, Resources.StewardRefusedNotAPackFormat, id);

    public string FormatStewardRefusedUnknownVersion(string id, string version)
        => string.Format(CultureInfo.CurrentCulture, Resources.StewardRefusedUnknownVersionFormat, id, version);

    public string StewardRefusedNotInFile => Resources.StewardRefusedNotInFile;

    public string FormatStewardRefusedNotPinned(string pack, string mod)
        => string.Format(CultureInfo.CurrentCulture, Resources.StewardRefusedNotPinnedFormat, pack, mod);

    public string FormatStewardRefusedNotConfirmed(string reporter, string mod)
        => string.Format(CultureInfo.CurrentCulture, Resources.StewardRefusedNotConfirmedFormat, reporter, mod);

    public string StewardErrorSignedOut => Resources.StewardErrorSignedOut;

    public string StewardErrorNotSteward => Resources.StewardErrorNotSteward;

    public string StewardErrorNotFound => Resources.StewardErrorNotFound;

    public string FormatStewardErrorRefused(string detail)
        => string.Format(CultureInfo.CurrentCulture, Resources.StewardErrorRefusedFormat, detail);

    public string StewardErrorForbidden => Resources.StewardErrorForbidden;

    public string StewardErrorNetwork => Resources.StewardErrorNetwork;

    public string FormatStewardErrorUnreadable(string detail)
        => string.Format(CultureInfo.CurrentCulture, Resources.StewardErrorUnreadableFormat, detail);

    public string StewardErrorUnexpected => Resources.StewardErrorUnexpected;

    public string StewardAmend => Resources.StewardAmend;

    public string FormatStewardAmendTitle(string id)
        => string.Format(CultureInfo.CurrentCulture, Resources.StewardAmendTitleFormat, id);

    public string StewardAmendExplanation => Resources.StewardAmendExplanation;

    public string StewardAmendLoading => Resources.StewardAmendLoading;

    public string StewardAmendReleases => Resources.StewardAmendReleases;

    public string StewardAmendChecked => Resources.StewardAmendChecked;

    public string StewardAmendUpTo => Resources.StewardAmendUpTo;

    public string StewardAmendAll => Resources.StewardAmendAll;

    public string StewardAmendChange => Resources.StewardAmendChange;

    public string StewardAmendOnBehalf => Resources.StewardAmendOnBehalf;

    public string StewardAmendOnBehalfHint => Resources.StewardAmendOnBehalfHint;

    public string StewardAmendAuthorRequest => Resources.StewardAmendAuthorRequest;

    public string StewardAmendInvalidAuthorRequest => Resources.StewardAmendInvalidAuthorRequest;

    public string StewardAmendGameMin => Resources.StewardAmendGameMin;

    public string StewardAmendGameMinAuthor => Resources.StewardAmendGameMinAuthor;

    public string StewardAmendGameMax => Resources.StewardAmendGameMax;

    public string StewardAmendGameMaxAuthor => Resources.StewardAmendGameMaxAuthor;

    public string StewardAmendRemoveGameMax => Resources.StewardAmendRemoveGameMax;

    public string StewardAmendGameHint => Resources.StewardAmendGameHint;

    public string FormatStewardAmendNow(string value)
        => string.Format(CultureInfo.CurrentCulture, Resources.StewardAmendNowFormat, value);

    public string FormatStewardAmendNowDiffers(string values)
        => string.Format(CultureInfo.CurrentCulture, Resources.StewardAmendNowDiffersFormat, values);

    public string StewardAmendNotSet => Resources.StewardAmendNotSet;

    public string StewardAmendNarrows => Resources.StewardAmendNarrows;

    public string StewardAmendWidens => Resources.StewardAmendWidens;

    public string StewardAmendWidensOnBehalf => Resources.StewardAmendWidensOnBehalf;

    public string StewardAmendSame => Resources.StewardAmendSame;

    public string FormatStewardAmendStated(string kind)
        => string.Format(CultureInfo.CurrentCulture, Resources.StewardAmendStatedFormat, kind);

    public string StewardAmendReadingFiles => Resources.StewardAmendReadingFiles;

    public string StewardAmendNowMark => Resources.StewardAmendNowMark;

    public string StewardAmendNotStated => Resources.StewardAmendNotStated;

    public string StewardAmendSelectForValues => Resources.StewardAmendSelectForValues;

    public string StewardAmendLoaderMin => Resources.StewardAmendLoaderMin;

    public string StewardAmendLoaderMinAuthor => Resources.StewardAmendLoaderMinAuthor;

    public string StewardAmendRemoveLoaderMin => Resources.StewardAmendRemoveLoaderMin;

    public string StewardAmendLoaderMax => Resources.StewardAmendLoaderMax;

    public string StewardAmendLoaderMaxAuthor => Resources.StewardAmendLoaderMaxAuthor;

    public string StewardAmendRemoveLoaderMax => Resources.StewardAmendRemoveLoaderMax;

    public string StewardAmendYank => Resources.StewardAmendYank;

    public string StewardAmendUnyank => Resources.StewardAmendUnyank;

    public string StewardAmendChangeOs => Resources.StewardAmendChangeOs;

    public string StewardAmendOsHint => Resources.StewardAmendOsHint;

    public string StewardAmendDependencies => Resources.StewardAmendDependencies;

    public string StewardAmendDependenciesHint => Resources.StewardAmendDependenciesHint;

    public string StewardAmendDependenciesHintAuthor => Resources.StewardAmendDependenciesHintAuthor;

    public string StewardAmendAddDependency => Resources.StewardAmendAddDependency;

    public string StewardAmendBoundDependency => Resources.StewardAmendBoundDependency;

    public string StewardAmendBoundDependencyAuthor => Resources.StewardAmendBoundDependencyAuthor;

    public string StewardAmendKindUnchanged => Resources.StewardAmendKindUnchanged;

    public string StewardAmendRemoveMin => Resources.StewardAmendRemoveMin;

    public string StewardAmendRemoveMax => Resources.StewardAmendRemoveMax;

    public string StewardAmendRemoveDependency => Resources.StewardAmendRemoveDependency;

    public string StewardAmendReadingArchive => Resources.StewardAmendReadingArchive;

    public string StewardAmendDeclaredByArchive => Resources.StewardAmendDeclaredByArchive;

    public string StewardAmendArchiveUnreadable => Resources.StewardAmendArchiveUnreadable;

    public string StewardAmendReasonHint => Resources.StewardAmendReasonHint;

    public string StewardAmendPreview => Resources.StewardAmendPreview;

    public string StewardAmendPreviewing => Resources.StewardAmendPreviewing;

    public string StewardAmendPreviewHeading => Resources.StewardAmendPreviewHeading;

    public string StewardAmendUnchanged => Resources.StewardAmendUnchanged;

    public string StewardAmendNothing => Resources.StewardAmendNothing;

    public string StewardAmendChanged => Resources.StewardAmendChanged;

    public string StewardAmendRefusedInvalidChange => Resources.StewardAmendRefusedInvalidChange;

    public string StewardAmendRefusedMonthNotOver => Resources.StewardAmendRefusedMonthNotOver;

    public string StewardAmendRefusedUnknownMonth => Resources.StewardAmendRefusedUnknownMonth;

    public string StewardAmendRefusedUnknownRelease => Resources.StewardAmendRefusedUnknownRelease;

    public string StewardAmendNoReleases => Resources.StewardAmendNoReleases;

    public string StewardAmendRefusedNotStamperFile => Resources.StewardAmendRefusedNotStamperFile;

    public string StewardAmendRefusedNoLoader => Resources.StewardAmendRefusedNoLoader;

    public string StewardAmendRefusedNoDependency => Resources.StewardAmendRefusedNoDependency;

    public string StewardAmendRefusedWidens => Resources.StewardAmendRefusedWidens;

    public string StewardAmendRefusedOutsideClass => Resources.StewardAmendRefusedOutsideClass;

    public string StewardAmendRefusedUnreadableArchive => Resources.StewardAmendRefusedUnreadableArchive;

    public string StewardAmendErrorNotSteward => Resources.StewardAmendErrorNotSteward;

    public string StewardAmendErrorNotFound => Resources.StewardAmendErrorNotFound;

    public string FormatStewardAmendErrorUnreadable(string detail)
        => string.Format(CultureInfo.CurrentCulture, Resources.StewardAmendErrorUnreadableFormat, detail);

    public string SettingsGitHubSignOutHint => Resources.SettingsGitHubSignOutHint;

    public string SettingsGitHubSignOut => Resources.SettingsGitHubSignOut;

    public string SettingsGitHubManageAccess => Resources.SettingsGitHubManageAccess;

    public string SettingsGitHubStaySignedIn => Resources.SettingsGitHubStaySignedIn;

    public string SettingsGitHubStaySignedInHint => Resources.SettingsGitHubStaySignedInHint;

    public string SettingsGitHubResuming => Resources.SettingsGitHubResuming;

    public string SettingsGitHubKeepUnsupported => Resources.SettingsGitHubKeepUnsupported;

    public string SettingsGitHubKeepMissing => Resources.SettingsGitHubKeepMissing;

    public string SettingsGitHubKeepRefused => Resources.SettingsGitHubKeepRefused;

    public string GitHubSignInTitle => Resources.GitHubSignInTitle;

    public string GitHubSignInHint => Resources.GitHubSignInHint;

    public string GitHubSignInCodeWarning => Resources.GitHubSignInCodeWarning;

    public string GitHubSignInGettingCode => Resources.GitHubSignInGettingCode;

    public string GitHubSignInCopyAndOpen => Resources.GitHubSignInCopyAndOpen;

    public string GitHubSignInWaiting => Resources.GitHubSignInWaiting;

    public string GitHubSignInExpired => Resources.GitHubSignInExpired;

    public string GitHubSignInDenied => Resources.GitHubSignInDenied;

    public string GitHubSignInClientRejected => Resources.GitHubSignInClientRejected;

    public string GitHubSignInCodeRejected => Resources.GitHubSignInCodeRejected;

    public string GitHubSignInRequestRejected => Resources.GitHubSignInRequestRejected;

    public string GitHubSignInDeviceFlowDisabled => Resources.GitHubSignInDeviceFlowDisabled;

    public string GitHubSignInNetworkError => Resources.GitHubSignInNetworkError;

    public string GitHubSignInUnexpected => Resources.GitHubSignInUnexpected;

    public string LibraryFolderMoving => Resources.LibraryFolderMoving;

    public string FormatLibraryFolderCopying(int files, int totalFiles, string megabytes, string totalMegabytes)
        => string.Format(CultureInfo.CurrentCulture, Resources.LibraryFolderCopyingFormat, files, totalFiles, megabytes, totalMegabytes);

    public string FormatGameBuildCopying(int files, int totalFiles, string size, string totalSize)
        => string.Format(CultureInfo.CurrentCulture, Resources.GameBuildCopyingFormat, files, totalFiles, size, totalSize);

    public string LibraryFolderRemovingOldFiles => Resources.LibraryFolderRemovingOldFiles;

    public string FormatLibraryFolderMoved(string folder)
        => string.Format(CultureInfo.CurrentCulture, Resources.LibraryFolderMovedFormat, folder);

    public string FormatLibraryFolderMovedOldFilesRemain(string folder, string previousFolder)
        => string.Format(CultureInfo.CurrentCulture, Resources.LibraryFolderMovedOldFilesRemainFormat, folder, previousFolder);

    public string FormatLibraryFolderAdopted(string folder)
        => string.Format(CultureInfo.CurrentCulture, Resources.LibraryFolderAdoptedFormat, folder);

    public string LibraryFolderCancelled => Resources.LibraryFolderCancelled;

    public string FormatLibraryFolderFailed(string reason)
        => string.Format(CultureInfo.CurrentCulture, Resources.LibraryFolderFailedFormat, reason);

    public string FormatLibraryFolderReloadFailed(string folder, string reason)
        => string.Format(CultureInfo.CurrentCulture, Resources.LibraryFolderReloadFailedFormat, folder, reason);

    public string FormatLibraryFolderNotAbsolute(string folder)
        => string.Format(CultureInfo.CurrentCulture, Resources.LibraryFolderNotAbsoluteFormat, folder);

    public string FormatLibraryFolderIsFile(string folder)
        => string.Format(CultureInfo.CurrentCulture, Resources.LibraryFolderIsFileFormat, folder);

    public string LibraryFolderCurrent => Resources.LibraryFolderCurrent;

    public string FormatLibraryFolderInsideCurrent(string currentFolder)
        => string.Format(CultureInfo.CurrentCulture, Resources.LibraryFolderInsideCurrentFormat, currentFolder);

    public string FormatLibraryFolderContainsCurrent(string currentFolder)
        => string.Format(CultureInfo.CurrentCulture, Resources.LibraryFolderContainsCurrentFormat, currentFolder);

    public string FormatLibraryFolderInsideBoreaFolder(string boreaFolder)
        => string.Format(CultureInfo.CurrentCulture, Resources.LibraryFolderInsideBoreaFolderFormat, boreaFolder);

    public string FormatLibraryFolderContainsBoreaFolder(string boreaFolder)
        => string.Format(CultureInfo.CurrentCulture, Resources.LibraryFolderContainsBoreaFolderFormat, boreaFolder);

    public string LibraryFolderInsideGame => Resources.LibraryFolderInsideGame;

    public string LibraryFolderInsideProfile => Resources.LibraryFolderInsideProfile;

    public string FormatLibraryFolderNotWritable(string folder)
        => string.Format(CultureInfo.CurrentCulture, Resources.LibraryFolderNotWritableFormat, folder);

    public string FormatLibraryFolderTargetNotEmpty(string folder)
        => string.Format(CultureInfo.CurrentCulture, Resources.LibraryFolderTargetNotEmptyFormat, folder);

    public string FormatLibraryFolderBothHaveInstances(string currentFolder, string folder)
        => string.Format(CultureInfo.CurrentCulture, Resources.LibraryFolderBothHaveInstancesFormat, currentFolder, folder);

    public string LibraryFolderGameRunning => Resources.LibraryFolderGameRunning;

    public string LibraryFolderBoreaRunning => Resources.LibraryFolderBoreaRunning;

    public string LibraryFolderInstanceBusy => Resources.LibraryFolderInstanceBusy;

    public string LibraryFolderWaitForTask => Resources.LibraryFolderWaitForTask;

    public string LibraryFolderBusy => Resources.LibraryFolderBusy;

    public string UpdateAvailable => Resources.UpdateAvailable;

    public string UpdatePreRelease => Resources.UpdatePreRelease;

    public string UpdateViewRelease => Resources.UpdateViewRelease;

    public string UpdateSeeMore => Resources.UpdateSeeMore;

    public string UpdateDismiss => Resources.UpdateDismiss;

    public string UpdateNotesTitle => Resources.UpdateNotesTitle;

    public string UpdateInstalled => Resources.UpdateInstalled;

    public string UpdateNoNotes => Resources.UpdateNoNotes;

    public string UpdateNotesUnknown => Resources.UpdateNotesUnknown;

    public string WhatsNewTitle => Resources.WhatsNewTitle;

    public string SelfUpdateNow => Resources.SelfUpdateNow;

    public string FormatSelfUpdateDownloading(string version, int percent)
        => string.Format(CultureInfo.CurrentCulture, Resources.SelfUpdateDownloadingFormat, version, percent);

    public string FormatSelfUpdateVerifying(string version)
        => string.Format(CultureInfo.CurrentCulture, Resources.SelfUpdateVerifyingFormat, version);

    public string FormatSelfUpdateUnpacking(string version)
        => string.Format(CultureInfo.CurrentCulture, Resources.SelfUpdateUnpackingFormat, version);

    public string FormatSelfUpdateInstalling(string version)
        => string.Format(CultureInfo.CurrentCulture, Resources.SelfUpdateInstallingFormat, version);

    public string FormatSelfUpdateReady(string version)
        => string.Format(CultureInfo.CurrentCulture, Resources.SelfUpdateReadyFormat, version);

    public string FormatSelfUpdatePackageManaged(string packageManager)
        => string.Format(CultureInfo.CurrentCulture, Resources.SelfUpdatePackageManagedFormat, packageManager);

    public string SelfUpdatePackageManaged => Resources.SelfUpdatePackageManaged;

    public string SelfUpdateReadOnly => Resources.SelfUpdateReadOnly;

    public string SelfUpdateNotAReleaseBuild => Resources.SelfUpdateNotAReleaseBuild;

    public string SelfUpdateUnsupportedPlatform => Resources.SelfUpdateUnsupportedPlatform;

    public string SelfUpdateDownloadFailed => Resources.SelfUpdateDownloadFailed;

    public string SelfUpdateChecksumFailed => Resources.SelfUpdateChecksumFailed;

    public string SelfUpdateUnpackFailed => Resources.SelfUpdateUnpackFailed;

    public string SelfUpdateInstallFailed => Resources.SelfUpdateInstallFailed;

    public string FormatSelfUpdateRestoreFailed(string replacedName, string programName)
        => string.Format(CultureInfo.CurrentCulture, Resources.SelfUpdateRestoreFailedFormat, replacedName, programName);

    public string FormatSelfUpdateStartAgain(string version)
        => string.Format(CultureInfo.CurrentCulture, Resources.SelfUpdateStartAgainFormat, version);

    public string GameBuildAvailable => Resources.GameBuildAvailable;

    public string FormatGameBuildKeepHint(string instance, string build)
        => string.Format(CultureInfo.CurrentCulture, Resources.GameBuildKeepHintFormat, instance, build);

    public string FormatLoaderUpdateUrgent(string loader, string installed, string game, string offer)
        => string.Format(CultureInfo.CurrentCulture, Resources.LoaderUpdateUrgentFormat, loader, installed, game, offer);

    public string FormatLoaderUpdateUrgentKept(string instance, string build, string loader, string installed, string offer)
        => string.Format(CultureInfo.CurrentCulture, Resources.LoaderUpdateUrgentKeptFormat, instance, build, loader, installed, offer);

    public string FormatLoaderUpdateNone(string loader, string installed, string game)
        => string.Format(CultureInfo.CurrentCulture, Resources.LoaderUpdateNoneFormat, loader, installed, game);

    public string FormatLoaderNeedsNewerGame(string loader, string installed, string game)
        => string.Format(CultureInfo.CurrentCulture, Resources.LoaderNeedsNewerGameFormat, loader, installed, game);

    public string FormatLoaderUpdateAvailable(string loader, string offer)
        => string.Format(CultureInfo.CurrentCulture, Resources.LoaderUpdateAvailableFormat, loader, offer);

    public string FormatLoaderUpdateAction(string loader, string offer)
        => string.Format(CultureInfo.CurrentCulture, Resources.LoaderUpdateActionFormat, loader, offer);

    public string LoaderUpdateGameRunning => Resources.LoaderUpdateGameRunning;

    public string FormatLoaderPinnedMissing(string loader, string version, string instance)
        => string.Format(CultureInfo.CurrentCulture, Resources.LoaderPinnedMissingFormat, loader, version, instance);

    public string FormatLoaderPinnedIncompatible(string loader, string version, string instance, string game)
        => string.Format(CultureInfo.CurrentCulture, Resources.LoaderPinnedIncompatibleFormat, loader, version, instance, game);

    public string FormatLoaderInstallAction(string loader, string version)
        => string.Format(CultureInfo.CurrentCulture, Resources.LoaderInstallActionFormat, loader, version);

    public string LoaderChangeAction => Resources.LoaderChangeAction;

    public string GameBuildDownload => Resources.GameBuildDownload;

    public string GameBuildOpenInAhwoo => Resources.GameBuildOpenInAhwoo;

    public string GamePatchNotesTitle => Resources.GamePatchNotesTitle;

    public string GamePatchNotesEmpty => Resources.GamePatchNotesEmpty;

    public string GamePatchNotesNotInstalled => Resources.GamePatchNotesNotInstalled;

    public string GamePatchNotesLoading => Resources.GamePatchNotesLoading;

    public string GamePatchNotesLoadFailed => Resources.GamePatchNotesLoadFailed;

    public string FormatGamePatchNotesCapped(int count)
        => string.Format(CultureInfo.CurrentCulture, Resources.GamePatchNotesCappedFormat, count);

    public string GameShapeBrokenTitle => Resources.GameShapeBrokenTitle;

    public string FormatGameShapeBroken(string? build, string assumptions)
        => build is null
            ? string.Format(CultureInfo.CurrentCulture, Resources.GameShapeBrokenUnknownBuildFormat, assumptions)
            : string.Format(CultureInfo.CurrentCulture, Resources.GameShapeBrokenFormat, build, assumptions);

    public string GameShapeUntestedTitle => Resources.GameShapeUntestedTitle;

    public string FormatGameShapeUntested(string build, string newestVerified)
        => string.Format(CultureInfo.CurrentCulture, Resources.GameShapeUntestedFormat, build, newestVerified);

    public string GameShapeReport => Resources.GameShapeReport;

    public string AnnouncementOpenLink => Resources.AnnouncementOpenLink;

    public string SystemDefaultRegionalFormat => Resources.SystemDefaultRegionalFormat;

    public string HandoverFailed => Resources.HandoverFailed;

    public string HomeCurrentInstall => Resources.HomeCurrentInstall;

    public string HomeRecentlyUpdated => Resources.HomeRecentlyUpdated;

    public string HomeDiscoverMods => Resources.HomeDiscoverMods;

    public string HomeDiscoverVehicles => Resources.HomeDiscoverVehicles;

    public string HomeNewMods => Resources.HomeNewMods;

    public string HomeNewVehicles => Resources.HomeNewVehicles;

    public string HomeMostDownloaded => Resources.HomeMostDownloaded;

    public string FormatHomeListedOn(string date)
        => string.Format(CultureInfo.CurrentCulture, Resources.HomeListedOnFormat, date);

    public string HomeNoGameVersion => Resources.HomeNoGameVersion;

    public string HomeSetupNotSaved => Resources.HomeSetupNotSaved;

    public string HomeSetupFolderMissing => Resources.HomeSetupFolderMissing;

    public string HomeSetupNotGameFolder => Resources.HomeSetupNotGameFolder;

    public string HomeNoInstance => Resources.HomeNoInstance;

    public string HomeNoActiveInstance => Resources.HomeNoActiveInstance;

    public string HomeInstanceSourceCustom => Resources.HomeInstanceSourceCustom;

    public string FormatHomeUpdates(int count) => FormatCount(count, Resources.HomeUpdate, Resources.HomeUpdatesFormat);

    public string ContentTypeMod => Resources.ContentTypeMod;

    public string LibraryNewInstancePlaceholder => Resources.LibraryNewInstancePlaceholder;

    public string LibraryCreate => Resources.LibraryCreate;

    public string LibraryNewInstance => Resources.LibraryNewInstance;

    public string LibraryImportFromProfile => Resources.LibraryImportFromProfile;

    public string LibraryImportFromProfileToolTip => Resources.LibraryImportFromProfileToolTip;

    public string LibraryActivate => Resources.LibraryActivate;

    public string LibraryRename => Resources.LibraryRename;

    public string LibraryLaunchArguments => Resources.LibraryLaunchArguments;

    public string LibraryOpenFolder => Resources.LibraryOpenFolder;

    public string LibraryOpenScreenshotsFolder => Resources.LibraryOpenScreenshotsFolder;

    public string LibraryDelete => Resources.LibraryDelete;

    public string LibrarySave => Resources.LibrarySave;

    public string LibraryCancel => Resources.LibraryCancel;

    public string LibraryEmpty => Resources.LibraryEmpty;

    public string LibraryNeverPlayed => Resources.LibraryNeverPlayed;

    public string LibrarySortName => Resources.LibrarySortName;

    public string LibrarySortLastPlayed => Resources.LibrarySortLastPlayed;

    public string LibraryActiveHeading => Resources.LibraryActiveHeading;

    public string LibraryOtherInstancesHeading => Resources.LibraryOtherInstancesHeading;

    public string LibraryTabInstances => Resources.LibraryTabInstances;

    public string LibraryTabScreenshots => Resources.LibraryTabScreenshots;

    public string ScreenshotsFilterName => Resources.ScreenshotsFilterName;

    public string ScreenshotsAll => Resources.ScreenshotsAll;

    public string FormatScreenshotCount(int count)
        => FormatCount(count, Resources.ScreenshotsCountOne, Resources.ScreenshotsCountFormat);

    public string ScreenshotsRefresh => Resources.ScreenshotsRefresh;

    public string ScreenshotsEmpty => Resources.ScreenshotsEmpty;

    public string ScreenshotOpen => Resources.ScreenshotOpen;

    public string ScreenshotShowInFolder => Resources.ScreenshotShowInFolder;

    public string ScreenshotCopyPath => Resources.ScreenshotCopyPath;

    public string ScreenshotPathCopied => Resources.ScreenshotPathCopied;

    public string InstanceScreenshotsHeading => Resources.InstanceScreenshotsHeading;

    public string ScreenshotsShowAll => Resources.ScreenshotsShowAll;

    public string FormatNewScreenshots(int count)
        => FormatCount(count, Resources.ScreenshotsNewOne, Resources.ScreenshotsNewFormat);

    public string ScreenshotsShow => Resources.ScreenshotsShow;

    public string FormatLibraryLastPlayed(string date)
        => string.Format(CultureInfo.CurrentCulture, Resources.LibraryLastPlayedFormat, date);

    public string FormatLibraryModCount(int count)
        => string.Format(CultureInfo.CurrentCulture, Resources.LibraryModCountFormat, count);

    public string FormatLibraryNowActive(string instanceName)
        => string.Format(CultureInfo.CurrentCulture, Resources.LibraryNowActiveFormat, instanceName);

    public string LibraryImportModList => Resources.LibraryImportModList;

    public string LibraryMoreActions => Resources.LibraryMoreActions;

    public string LibraryDuplicate => Resources.LibraryDuplicate;

    public string LibraryExportModList => Resources.LibraryExportModList;

    public string LibraryCopyModList => Resources.LibraryCopyModList;

    public string LibraryMakePack => Resources.LibraryMakePack;

    public string ModListDuplicateTitle => Resources.ModListDuplicateTitle;

    public string ModListFileType => Resources.ModListFileType;

    public string InstanceTabContent => Resources.InstanceTabContent;

    public string InstanceTabGameData => Resources.InstanceTabGameData;

    public string InstanceTabLog => Resources.InstanceTabLog;

    public string InstanceGroupModpacks => Resources.InstanceGroupModpacks;

    public string InstanceGroupMods => Resources.InstanceGroupMods;

    public string InstanceGroupModLoaders => Resources.InstanceGroupModLoaders;

    public string InstanceGroupOther => Resources.InstanceGroupOther;

    public string InstanceGroupVehicles => Resources.InstanceGroupVehicles;

    public string InstanceGroupSaves => Resources.InstanceGroupSaves;

    public string InstanceGroupDependencies => Resources.InstanceGroupDependencies;

    public string InstanceGroupNotManaged => Resources.InstanceGroupNotManaged;

    public string InstanceEmptyContent => Resources.InstanceEmptyContent;

    public string ContentInsideInstance => Resources.ContentInsideInstance;

    public string ContentViewInstance => Resources.ContentViewInstance;

    public string ContentInactiveInstance => Resources.ContentInactiveInstance;

    public string InstanceContentNotInIndex => Resources.InstanceContentNotInIndex;

    public string ManualInstallsInfo => Resources.ManualInstallsInfo;

    public string ManualInstallsInIndex => Resources.ManualInstallsInIndex;

    public string ManualInstallsNotInIndex => Resources.ManualInstallsNotInIndex;

    public string ManualInstallsNoUpdates => Resources.ManualInstallsNoUpdates;
    public string ManualInstallsEmptyHint => Resources.ManualInstallsEmptyHint;

    public string ManualInstallsNoMatch => Resources.ManualInstallsNoMatch;

    public string ManualInstallsNotRecorded => Resources.ManualInstallsNotRecorded;

    public string ManualInstallsChecking => Resources.ManualInstallsChecking;

    public string ManualInstallsManage => Resources.ManualInstallsManage;

    public string ManualInstallsReplace => Resources.ManualInstallsReplace;

    public string ManualInstallsDeleteAndReplace => Resources.ManualInstallsDeleteAndReplace;

    public string ManualInstallsInstanceChanged => Resources.ManualInstallsInstanceChanged;

    public string GameDataEmpty => Resources.GameDataEmpty;

    public string GameDataNameSettings => Resources.GameDataNameSettings;

    public string GameDataNameHudLayouts => Resources.GameDataNameHudLayouts;

    public string GameDataNameCrashDumps => Resources.GameDataNameCrashDumps;

    public string GameDataNameScreenshots => Resources.GameDataNameScreenshots;

    public string GameDataNameExports => Resources.GameDataNameExports;

    public string FormatGameDataScreenshots(int count, string size)
        => count == 1
            ? string.Format(CultureInfo.CurrentCulture, Resources.GameDataScreenshotsOneFormat, size)
            : string.Format(CultureInfo.CurrentCulture, Resources.GameDataScreenshotsFormat, count, size);

    public string GameSaveNoVehicles => Resources.GameSaveNoVehicles;

    public string GameSaveNoSaves => Resources.GameSaveNoSaves;

    public string GameSaveFindVehicles => Resources.GameSaveFindVehicles;

    public string GameSaveFindSaves => Resources.GameSaveFindSaves;

    public string GameSaveOlderBuild => Resources.GameSaveOlderBuild;

    public string GameSaveChangedSinceInstall => Resources.GameSaveChangedSinceInstall;

    public string GameSaveViewPage => Resources.GameSaveViewPage;

    public string GameSaveBackUp => Resources.GameSaveBackUp;

    public string GameSaveShare => Resources.GameSaveShare;

    public string GameSaveShareTip => Resources.GameSaveShareTip;

    public string GameSaveCopyToInstance => Resources.GameSaveCopyToInstance;

    public string GameSaveCopy => Resources.GameSaveCopy;

    public string GameSaveCopyModsNote => Resources.GameSaveCopyModsNote;

    public string GameSaveNoOtherInstance => Resources.GameSaveNoOtherInstance;

    public string GameSaveReplace => Resources.GameSaveReplace;

    public string GameSaveDeleteConfirm => Resources.GameSaveDeleteConfirm;

    public string GameSaveRenameSaveTitle => Resources.GameSaveRenameSaveTitle;

    public string GameSaveRenameContinue => Resources.GameSaveRenameContinue;

    public string GameSaveRenameChooseAnother => Resources.GameSaveRenameChooseAnother;

    public string GameSaveRenameVehicleTitle => Resources.GameSaveRenameVehicleTitle;

    public string GameSaveNameRules => Resources.GameSaveNameRules;

    public string GameSaveNameNeedsLetter => Resources.GameSaveNameNeedsLetter;

    public string GameSaveSaveNameTaken => Resources.GameSaveSaveNameTaken;

    public string GameSaveVehicleNameTaken => Resources.GameSaveVehicleNameTaken;

    public string GameSaveCloseGame => Resources.GameSaveCloseGame;

    public string GameSaveCopyFromProfile => Resources.GameSaveCopyFromProfile;

    public string MoreInformation => Resources.MoreInformation;

    public string FormatGameSaveProfileInfo(string folder)
        => string.Format(CultureInfo.CurrentCulture, Resources.GameSaveProfileInfoFormat, folder);

    public string GameSaveInstanceStartsEmpty => Resources.GameSaveInstanceStartsEmpty;

    public string GameSaveProfileEmpty => Resources.GameSaveProfileEmpty;

    public string FormatGameSaveProfileSelected(int selected, int total)
        => string.Format(CultureInfo.CurrentCulture, Resources.GameSaveProfileSelectedFormat, selected, total);

    public string GameSaveExistsInInstance => Resources.GameSaveExistsInInstance;

    public string GameSaveProfileReplace => Resources.GameSaveProfileReplace;

    public string GameSavesNothingToBackUp => Resources.GameSavesNothingToBackUp;

    public string InstanceBackUpAllSaves => Resources.InstanceBackUpAllSaves;

    public string BackupsTitle => Resources.BackupsTitle;

    public string BackupsEmpty => Resources.BackupsEmpty;

    public string BackupRestore => Resources.BackupRestore;

    public string BackupUnknownOrigin => Resources.BackupUnknownOrigin;

    public string BackupDeleteConfirm => Resources.BackupDeleteConfirm;

    public string GameLogOpen => Resources.GameLogOpen;

    public string GameLogMissing => Resources.GameLogMissing;

    public string GameLogReload => Resources.GameLogReload;

    public string GameLogCopy => Resources.GameLogCopy;

    public string InstancePlay => Resources.InstancePlay;

    public string InstanceUpdateAll => Resources.InstanceUpdateAll;

    public string InstanceNoPlaytime => Resources.InstanceNoPlaytime;

    public string InstancePlaytimeUnknown => Resources.InstancePlaytimeUnknown;

    public string InstancePlaytimeToolTip => Resources.InstancePlaytimeToolTip;

    public string InstancePlaytimeUnknownToolTip => Resources.InstancePlaytimeUnknownToolTip;

    public string FormatInstancePlayed(string duration)
        => string.Format(CultureInfo.CurrentCulture, Resources.InstancePlayedFormat, duration);

    public string FormatInstancePlayedRunning(string duration)
        => string.Format(CultureInfo.CurrentCulture, Resources.InstancePlayedRunningFormat, duration);

    public string FormatInstanceSessions(int count)
        => FormatCount(count, Resources.InstanceSessionOne, Resources.InstanceSessionsFormat);

    /// <summary>"12 h 40 min", or "40 min" under an hour, with the minutes rounded down.</summary>
    public string FormatDuration(TimeSpan duration)
        => duration.TotalHours >= 1
            ? string.Format(CultureInfo.CurrentCulture, Resources.DurationHoursMinutesFormat, (int)duration.TotalHours, duration.Minutes)
            : string.Format(CultureInfo.CurrentCulture, Resources.DurationMinutesFormat, (int)duration.TotalMinutes);

    public string ContentRemove => Resources.ContentRemove;

    public string ContentRemoveConfirm => Resources.ContentRemoveConfirm;

    public string FormatContentRemoveOrphans(string mods)
        => string.Format(CultureInfo.CurrentCulture, Resources.ContentRemoveOrphansFormat, mods);

    public string FormatContentRemoveChanged(string name, string files)
        => string.Format(CultureInfo.CurrentCulture, Resources.ContentRemoveChangedFormat, name, files);

    public string FormatChangedFilesMore(string files, int more)
        => string.Format(CultureInfo.CurrentCulture, Resources.ChangedFilesMoreFormat, files, more);

    public string FormatGameSaveDeleteChanged(string name, string files)
        => string.Format(CultureInfo.CurrentCulture, Resources.GameSaveDeleteChangedFormat, name, files);

    public string ContentGoneFromInstance => Resources.ContentGoneFromInstance;

    public string ContentRemoveSteps => Resources.ContentRemoveSteps;

    public string ContentChangeVersion => Resources.ContentChangeVersion;

    public string ContentPinVersion => Resources.ContentPinVersion;

    public string ContentUnpin => Resources.ContentUnpin;

    public string ContentDetachFromPack => Resources.ContentDetachFromPack;

    public string ContentAttachToPack => Resources.ContentAttachToPack;

    public string ContentDetached => Resources.ContentDetached;

    /// <summary>"Detached from Tools Pack, which pins 1.1.9. Attach it again from the row menu."</summary>
    public string FormatContentDetachedFrom(string pack, string version)
        => string.Format(CultureInfo.CurrentCulture, Resources.ContentDetachedFromFormat, pack, version);

    public string FormatContentDetachedFromPack(string pack)
        => string.Format(CultureInfo.CurrentCulture, Resources.ContentDetachedFromPackFormat, pack);

    /// <summary>"Changes to 0.8.44, the version that Tools Pack 1.0.0 pins"</summary>
    public string FormatContentAttachVersion(string version, string pack, string packVersion)
        => string.Format(CultureInfo.CurrentCulture, Resources.ContentAttachVersionFormat, version, pack, packVersion);

    /// <summary>"2 mods differ from Flight Planning Essentials 1.0.1"</summary>
    public string FormatInstancePackDifference(int count, string pack, string version)
        => string.Format(CultureInfo.CurrentCulture, count == 1 ? Resources.InstancePackDifferenceOne : Resources.InstancePackDifferenceFormat, count, pack, version);

    /// <summary>"Pinned at 1.2.0. Updates leave this mod at this version."</summary>
    public string FormatContentPinned(string version)
        => string.Format(CultureInfo.CurrentCulture, Resources.ContentPinnedFormat, version);

    public string FormatContentSharedOn(string host)
        => string.Format(CultureInfo.CurrentCulture, Resources.ContentSharedOnFormat, host);

    /// <summary>"2.0.0 needs Library >= 1.1.0, which is pinned at 1.0.0."</summary>
    public string FormatContentHeldByPin(string version, string dependency, string pinnedVersion)
        => string.Format(CultureInfo.CurrentCulture, Resources.ContentHeldByPinFormat, version, dependency, pinnedVersion);

    public string ContentNotOnDisk => Resources.ContentNotOnDisk;

    public string ContentNotOnDiskDetail => Resources.ContentNotOnDiskDetail;

    public string FormatContentGone(string date)
        => string.Format(CultureInfo.CurrentCulture, Resources.ContentGoneFormat, date);

    public string ContentNotOnDiskEnable => Resources.ContentNotOnDiskEnable;

    public string ContentInstallAgain => Resources.ContentInstallAgain;

    public string ContentRemoveFromList => Resources.ContentRemoveFromList;

    public string ContentRemoveFromListConfirm => Resources.ContentRemoveFromListConfirm;

    public string ToastMissingScanFailed => Resources.ToastMissingScanFailed;

    /// <summary>"The folder 'HudCore' has no mod.toml, so Borea cannot install over it."</summary>
    public string FormatContentFolderInTheWay(string folderName)
        => string.Format(CultureInfo.CurrentCulture, Resources.ContentFolderInTheWayFormat, folderName);

    /// <summary>"HudCore is on disk again, so Borea changed nothing."</summary>
    public string FormatContentBackOnDisk(string content)
        => string.Format(CultureInfo.CurrentCulture, Resources.ContentBackOnDiskFormat, content);

    /// <summary>"3 mods of this instance are not on disk."</summary>
    public string FormatInstanceModsMissing(int count)
        => FormatCount(count, Resources.InstanceModsMissingOne, Resources.InstanceModsMissingFormat);

    public string ContentOpenPage => Resources.ContentOpenPage;

    public string ContentAddFavorite => Resources.ContentAddFavorite;

    public string ContentRemoveFavorite => Resources.ContentRemoveFavorite;

    public string ContentManage => Resources.ContentManage;

    public string ContentManageConfirmAction => Resources.ContentManageConfirmAction;

    public string DiscoverTabMods => Resources.DiscoverTabMods;

    public string DiscoverTabModpacks => Resources.DiscoverTabModpacks;

    public string DiscoverTabVehicles => Resources.DiscoverTabVehicles;

    public string DiscoverTabSaves => Resources.DiscoverTabSaves;

    public string DiscoverTabLoaders => Resources.DiscoverTabLoaders;

    public string DiscoverSearchPlaceholder => Resources.DiscoverSearchPlaceholder;

    public string SearchClear => Resources.SearchClear;

    public string DiscoverSearchVehicles => Resources.DiscoverSearchVehicles;

    public string DiscoverSearchSaves => Resources.DiscoverSearchSaves;

    public string FormatDiscoverSearchCount(string count)
        => string.Format(CultureInfo.CurrentCulture, Resources.DiscoverSearchCountFormat, count);

    public string DiscoverHideInstalled => Resources.DiscoverHideInstalled;

    public string DiscoverHideIncompatible => Resources.DiscoverHideIncompatible;

    public string DiscoverFavoritesOnly => Resources.DiscoverFavoritesOnly;

    public string DiscoverStillMissingMods => Resources.DiscoverStillMissingMods;

    public string DiscoverFavorite => Resources.DiscoverFavorite;

    public string DiscoverInstalledInOtherInstances => Resources.DiscoverInstalledInOtherInstances;

    public string DiscoverCategory => Resources.DiscoverCategory;

    public string DiscoverCategoryParts => Resources.DiscoverCategoryParts;

    public string DiscoverCategoryCelestial => Resources.DiscoverCategoryCelestial;

    public string DiscoverCategoryGameplay => Resources.DiscoverCategoryGameplay;

    public string DiscoverCategoryUserInterface => Resources.DiscoverCategoryUserInterface;

    public string DiscoverCategoryVisual => Resources.DiscoverCategoryVisual;

    public string DiscoverCategoryAudio => Resources.DiscoverCategoryAudio;

    public string DiscoverCategoryTools => Resources.DiscoverCategoryTools;

    public string DiscoverCategoryLibrary => Resources.DiscoverCategoryLibrary;

    public string DiscoverCategoryOther => Resources.DiscoverCategoryOther;

    public string DiscoverGameVersionMin => Resources.DiscoverGameVersionMin;

    public string DiscoverGameVersionMax => Resources.DiscoverGameVersionMax;

    public string DiscoverGameVersionClearMin => Resources.DiscoverGameVersionClearMin;

    public string DiscoverGameVersionClearMax => Resources.DiscoverGameVersionClearMax;

    public string DiscoverOperatingSystem => Resources.DiscoverOperatingSystem;

    public string DiscoverLicense => Resources.DiscoverLicense;

    public string DiscoverLicenseFree => Resources.DiscoverLicenseFree;

    public string DiscoverLicenseFreeChip => Resources.DiscoverLicenseFreeChip;

    public string DiscoverLicenseFreeMeaning => Resources.DiscoverLicenseFreeMeaning;

    public string DiscoverLicenseNonCommercial => Resources.DiscoverLicenseNonCommercial;

    public string DiscoverLicenseNonCommercialChip => Resources.DiscoverLicenseNonCommercialChip;

    public string DiscoverLicenseNonCommercialMeaning => Resources.DiscoverLicenseNonCommercialMeaning;

    public string DiscoverLicenseOther => Resources.DiscoverLicenseOther;

    public string DiscoverLicenseOtherMeaning => Resources.DiscoverLicenseOtherMeaning;

    public string DiscoverLicenseExact => Resources.DiscoverLicenseExact;

    /// <summary>"3 licenses", for two or more chosen exact licenses.</summary>
    public string FormatDiscoverLicensesChosen(int count)
        => string.Format(CultureInfo.CurrentCulture, Resources.DiscoverLicensesChosenFormat, count);

    public string DiscoverLicenseClear => Resources.DiscoverLicenseClear;

    public string DiscoverLicenseListAll => Resources.DiscoverLicenseListAll;

    public string DiscoverLicenseListInGroups => Resources.DiscoverLicenseListInGroups;

    public string FormatDiscoverAuthorFilter(string author)
        => string.Format(CultureInfo.CurrentCulture, Resources.DiscoverAuthorFilterFormat, author);

    public string FormatDiscoverAuthorLink(string author)
        => string.Format(CultureInfo.CurrentCulture, Resources.DiscoverAuthorLinkFormat, author);

    public string DiscoverClearAll => Resources.DiscoverClearAll;

    public string DiscoverSortBy => Resources.DiscoverSortBy;

    public string DiscoverSortPopularity => Resources.DiscoverSortPopularity;

    public string DiscoverSortRecentlyUpdated => Resources.DiscoverSortRecentlyUpdated;

    public string DiscoverSortRecentlyListed => Resources.DiscoverSortRecentlyListed;

    public string DiscoverSortName => Resources.DiscoverSortName;

    public string DiscoverEmpty => Resources.DiscoverEmpty;

    public string DiscoverClearSearchAndFilters => Resources.DiscoverClearSearchAndFilters;

    public string DiscoverNoVehicles => Resources.DiscoverNoVehicles;

    public string DiscoverNoVehiclesHint => Resources.DiscoverNoVehiclesHint;

    public string DiscoverNoSaves => Resources.DiscoverNoSaves;

    public string DiscoverNoSavesHint => Resources.DiscoverNoSavesHint;

    public string DiscoverLoading => Resources.DiscoverLoading;

    public string DiscoverIndexRetry => Resources.DiscoverIndexRetry;

    public string DiscoverRefresh => Resources.DiscoverRefresh;

    public string DiscoverBackToTop => Resources.DiscoverBackToTop;

    public string DiscoverAdd => Resources.DiscoverAdd;

    public string DiscoverInstalled => Resources.DiscoverInstalled;

    public string DiscoverNoInstance => Resources.DiscoverNoInstance;

    public string DiscoverNoActiveInstance => Resources.DiscoverNoActiveInstance;

    public string DiscoverCreateInstance => Resources.DiscoverCreateInstance;

    public string DiscoverOpenLibrary => Resources.DiscoverOpenLibrary;

    public string DiscoverNoRelease => Resources.DiscoverNoRelease;

    public string LinkRefused => Resources.LinkRefused;

    public string FormatLinkNotInIndex(string id)
        => string.Format(CultureInfo.CurrentCulture, Resources.LinkNotInIndexFormat, id);

    public string FormatLinkAlreadyInstalled(string content, string instance)
        => string.Format(CultureInfo.CurrentCulture, Resources.LinkAlreadyInstalledFormat, content, instance);

    public string FormatLinkInstall(string content, string instance)
        => string.Format(CultureInfo.CurrentCulture, Resources.LinkInstallFormat, content, instance);

    public string FormatLinkVersionMissing(string version)
        => string.Format(CultureInfo.CurrentCulture, Resources.LinkVersionMissingFormat, version);

    public string FormatLinkVersionYanked(string version)
        => string.Format(CultureInfo.CurrentCulture, Resources.LinkVersionYankedFormat, version);

    public string FormatLinkVersionGone(string version)
        => string.Format(CultureInfo.CurrentCulture, Resources.LinkVersionGoneFormat, version);

    public string LinkModListTitle => Resources.LinkModListTitle;

    public string LinkModListNote => Resources.LinkModListNote;

    public string LinkModListNoteBlocked => Resources.LinkModListNoteBlocked;

    public string LinkModListUpdateTitle => Resources.LinkModListUpdateTitle;

    public string FormatLinkModListChoiceUpdate(string instance)
        => string.Format(CultureInfo.CurrentCulture, Resources.LinkModListChoiceUpdateFormat, instance);

    public string LinkModListChoiceNew => Resources.LinkModListChoiceNew;

    public string FormatLinkModListUpdateNote(string instance)
        => string.Format(CultureInfo.CurrentCulture, Resources.LinkModListUpdateNoteFormat, instance);

    public string FormatLinkModListKeepOwn(string mod, string version)
        => string.Format(CultureInfo.CurrentCulture, Resources.LinkModListKeepOwnFormat, mod, version);

    public string FormatLinkModListInstanceGone(string instance)
        => string.Format(CultureInfo.CurrentCulture, Resources.LinkModListInstanceGoneFormat, instance);

    public string FormatLinkModListInstanceBusy(string instance)
        => string.Format(CultureInfo.CurrentCulture, Resources.LinkModListInstanceBusyFormat, instance);

    public string FormatLinkModListUpdated(string instance)
        => string.Format(CultureInfo.CurrentCulture, Resources.LinkModListUpdatedFormat, instance);

    public string FormatLinkModListCount(int count)
        => string.Format(CultureInfo.CurrentCulture, Resources.LinkModListCountFormat, count);

    public string FormatLinkModListDependencies(string dependencies)
        => string.Format(CultureInfo.CurrentCulture, Resources.LinkModListDependenciesFormat, dependencies);

    public string FormatLinkModListLoader(string loader, string bounds)
        => string.Format(CultureInfo.CurrentCulture, Resources.LinkModListLoaderFormat, loader, bounds);

    public string LinkModListBlocked => Resources.LinkModListBlocked;

    public string LinkModListForm => Resources.LinkModListForm;

    public string LinkModListNoVersion => Resources.LinkModListNoVersion;

    public string LinkModListBadId => Resources.LinkModListBadId;

    public string LinkModListBadVersion => Resources.LinkModListBadVersion;

    public string LinkModListDuplicate => Resources.LinkModListDuplicate;

    public string FormatLinkModListTooMany(int count)
        => string.Format(CultureInfo.CurrentCulture, Resources.LinkModListTooManyFormat, count);

    public string FormatLinkModListBadName(int length)
        => string.Format(CultureInfo.CurrentCulture, Resources.LinkModListBadNameFormat, length);

    public string LinkModListBadListId => Resources.LinkModListBadListId;

    public string FormatLinkModListTooLong(int length)
        => string.Format(CultureInfo.CurrentCulture, Resources.LinkModListTooLongFormat, length);

    public string LinkModListRowNotInIndex => Resources.LinkModListRowNotInIndex;

    public string LinkModListRowNotAMod => Resources.LinkModListRowNotAMod;

    public string LinkModListRowVersionMissing => Resources.LinkModListRowVersionMissing;

    /// <param name="reason">The reason from the content index, which is shown as a quote because it is not translated.</param>
    public string FormatLinkModListRowYanked(string? reason) => string.IsNullOrWhiteSpace(reason)
        ? Resources.LinkModListRowYanked
        : string.Format(CultureInfo.CurrentCulture, Resources.LinkModListRowYankedFormat, reason.Trim());

    public string LinkModListRowVersionGone => Resources.LinkModListRowVersionGone;

    public string FormatLinkModListRowIncompatible(string gameMin)
        => string.Format(CultureInfo.CurrentCulture, Resources.LinkModListRowIncompatibleFormat, gameMin);

    public string FormatLinkModListRowAboveGameMax(string gameMax)
        => string.Format(CultureInfo.CurrentCulture, Resources.LinkModListRowAboveGameMaxFormat, gameMax);

    public string DiscoverListYourMod => Resources.DiscoverListYourMod;

    public string DiscoverForModAuthors => Resources.DiscoverForModAuthors;

    public string DiscoverForModAuthorsText => Resources.DiscoverForModAuthorsText;

    public string DiscoverShareVehicleHeading => Resources.DiscoverShareVehicleHeading;

    public string DiscoverShareVehicleText => Resources.DiscoverShareVehicleText;

    public string DiscoverShareVehicle => Resources.DiscoverShareVehicle;

    public string DiscoverShareSaveHeading => Resources.DiscoverShareSaveHeading;

    public string DiscoverShareSaveText => Resources.DiscoverShareSaveText;

    public string DiscoverShareSave => Resources.DiscoverShareSave;

    public string ListingIntro => Resources.ListingIntro;

    public string ListingShareCardTitle => Resources.ListingShareCardTitle;

    public string ListingShareCardText => Resources.ListingShareCardText;

    public string ListingShareCardAction => Resources.ListingShareCardAction;

    public string ListingNewTitle => Resources.ListingNewTitle;

    public string ListingNewHint => Resources.ListingNewHint;

    public string ListingSourcePlaceholder => Resources.ListingSourcePlaceholder;

    public string ListingReadSource => Resources.ListingReadSource;

    public string ListingStartEmpty => Resources.ListingStartEmpty;

    public string ListingPackTitle => Resources.ListingPackTitle;

    public string ListingShareVehicleTitle => Resources.ListingShareVehicleTitle;

    public string ListingShareSaveTitle => Resources.ListingShareSaveTitle;

    public string ListingPackHint => Resources.ListingPackHint;

    public string ListingStartPack => Resources.ListingStartPack;

    public string ListingChangeTitle => Resources.ListingChangeTitle;

    public string ListingChangeHint => Resources.ListingChangeHint;

    public string ListingSearchListed => Resources.ListingSearchListed;

    public string ListingYourMod => Resources.ListingYourMod;

    public string ListingNoListedMatch => Resources.ListingNoListedMatch;

    public string ListingNoListedVehicleMatch => Resources.ListingNoListedVehicleMatch;

    public string ListingNoListedSaveMatch => Resources.ListingNoListedSaveMatch;

    public string ListingNoListedOrPackMatch => Resources.ListingNoListedOrPackMatch;

    public string ListingLoad => Resources.ListingLoad;

    public string ListingSourceInvalid => Resources.ListingSourceInvalid;

    public string ListingReading => Resources.ListingReading;

    public string ListingStartOver => Resources.ListingStartOver;

    public string ListingNoRelease => Resources.ListingNoRelease;

    public string ListingAbout => Resources.ListingAbout;

    public string ListingLinks => Resources.ListingLinks;

    public string ListingReleases => Resources.ListingReleases;

    public string ListingCompatibility => Resources.ListingCompatibility;

    public string ListingDependencies => Resources.ListingDependencies;

    public string ListingTags => Resources.ListingTags;

    public string ListingImages => Resources.ListingImages;

    public string ListingStatus => Resources.ListingStatus;

    public string ListingId => Resources.ListingId;

    public string ListingIdHint => Resources.ListingIdHint;

    public string ListingPackIdHint => Resources.ListingPackIdHint;

    public string ListingName => Resources.ListingName;

    public string ListingAuthors => Resources.ListingAuthors;

    public string ListingAuthorsHint => Resources.ListingAuthorsHint;

    public string ListingAbstract => Resources.ListingAbstract;

    public string ListingAbstractHint => Resources.ListingAbstractHint;

    public string ListingDescription => Resources.ListingDescription;

    public string ListingDescriptionHint => Resources.ListingDescriptionHint;

    public string ListingDescriptionPreview => Resources.ListingDescriptionPreview;

    public string ListingLicense => Resources.ListingLicense;

    public string ListingLicenseHint => Resources.ListingLicenseHint;

    public string ListingForumsHint => Resources.ListingForumsHint;

    public string ListingForumsOptionalHint => Resources.ListingForumsOptionalHint;

    public string ListingReleasesGitHub => Resources.ListingReleasesGitHub;

    public string ListingReleasesSpaceDock => Resources.ListingReleasesSpaceDock;

    public string ListingReleasesAuthority => Resources.ListingReleasesAuthority;

    public string ListingReleasesSince => Resources.ListingReleasesSince;

    public string ListingReleasesSinceHint => Resources.ListingReleasesSinceHint;

    public string ListingReleasesTagPrefix => Resources.ListingReleasesTagPrefix;

    public string ListingReleasesTagPrefixHint => Resources.ListingReleasesTagPrefixHint;

    public string ListingReleasesHint => Resources.ListingReleasesHint;

    public string ListingGameMin => Resources.ListingGameMin;

    public string ListingGameMax => Resources.ListingGameMax;

    public string ListingGameMaxHint => Resources.ListingGameMaxHint;

    public string ListingGameHint => Resources.ListingGameHint;

    public string ListingGameMinFromArchiveHint => Resources.ListingGameMinFromArchiveHint;

    public string ShareFlowTitle => Resources.ShareFlowTitle;

    public string ShareFlowIntro => Resources.ShareFlowIntro;

    public string ShareStepChoose => Resources.ShareStepChoose;

    public string ShareChooseHeading => Resources.ShareChooseHeading;

    public string ShareChooseHint => Resources.ShareChooseHint;

    public string ShareSaveHoldsAll => Resources.ShareSaveHoldsAll;

    public string ShareChooseLoading => Resources.ShareChooseLoading;

    public string ShareChooseFirst => Resources.ShareChooseFirst;

    public string ShareGameRunning => Resources.ShareGameRunning;

    public string ShareGameRunningPublish => Resources.ShareGameRunningPublish;

    public string ShareNoInstance => Resources.ShareNoInstance;

    public string ShareNoVehicles => Resources.ShareNoVehicles;

    public string ShareNoSaves => Resources.ShareNoSaves;

    public string ShareProfileVehicles => Resources.ShareProfileVehicles;

    public string ShareProfileSaves => Resources.ShareProfileSaves;

    public string ShareNeedsNewName => Resources.ShareNeedsNewName;

    public string ShareNoBuild => Resources.ShareNoBuild;

    public string ShareAnother => Resources.ShareAnother;

    public string ShareStepDescribe => Resources.ShareStepDescribe;

    public string ShareNext => Resources.ShareNext;

    public string SharePreviewVehicle => Resources.SharePreviewVehicle;

    public string SharePreviewSave => Resources.SharePreviewSave;

    public string SharePreviewSentence => Resources.SharePreviewSentence;

    public string ShareDescribeVehicle => Resources.ShareDescribeVehicle;

    public string ShareDescribeSave => Resources.ShareDescribeSave;

    public string ShareNameHint => Resources.ShareNameHint;

    public string ShareYourName => Resources.ShareYourName;

    public string ShareYourNameHint => Resources.ShareYourNameHint;

    public string ShareOneSentence => Resources.ShareOneSentence;

    public string ShareOneSentenceHint => Resources.ShareOneSentenceHint;

    public string ShareSentenceVehicleExample => Resources.ShareSentenceVehicleExample;

    public string ShareSentenceSaveExample => Resources.ShareSentenceSaveExample;

    public string ShareLicenseHint => Resources.ShareLicenseHint;

    public string ShareLicenseInvalid => Resources.ShareLicenseInvalid;

    public string ShareLicensePlaceholder => Resources.ShareLicensePlaceholder;

    public string ShareLicenseCcBy => Resources.ShareLicenseCcBy;

    public string ShareLicenseCc0 => Resources.ShareLicenseCc0;

    public string ShareLicenseCcBySa => Resources.ShareLicenseCcBySa;

    public string ShareLicenseCcByNc => Resources.ShareLicenseCcByNc;

    public string ShareLicenseOther => Resources.ShareLicenseOther;

    public string ShareMoreOptions => Resources.ShareMoreOptions;

    public string ShareShortName => Resources.ShareShortName;

    public string ShareShortNameHint => Resources.ShareShortNameHint;

    public string ShareIdEmpty => Resources.ShareIdEmpty;

    public string ShareIdInvalid => Resources.ShareIdInvalid;

    public string ShareDescriptionHint => Resources.ShareDescriptionHint;

    public string ShareMissingName => Resources.ShareMissingName;

    public string ShareMissingAuthor => Resources.ShareMissingAuthor;

    public string ShareMissingSentence => Resources.ShareMissingSentence;

    public string ShareMissingLicense => Resources.ShareMissingLicense;

    public string ShareMissingId => Resources.ShareMissingId;

    public string ShareModsHeading => Resources.ShareModsHeading;

    public string ShareModsVehicleHint => Resources.ShareModsVehicleHint;

    public string ShareModsSaveHint => Resources.ShareModsSaveHint;

    public string ShareModChangedKind => Resources.ShareModChangedKind;

    public string ShareModProblem => Resources.ShareModProblem;

    public string ShareModsNone => Resources.ShareModsNone;

    public string ShareAddMod => Resources.ShareAddMod;

    public string SharePicturesHeading => Resources.SharePicturesHeading;

    public string SharePictureAdd => Resources.SharePictureAdd;

    public string ShareScreenshotsHeading => Resources.ShareScreenshotsHeading;

    public string SharePictureCover => Resources.SharePictureCover;

    public string SharePictureUnreadable => Resources.SharePictureUnreadable;

    public string SharePicturesSent => Resources.SharePicturesSent;

    public string ShareCoverDrawing => Resources.ShareCoverDrawing;

    public string ShareCoverMissing => Resources.ShareCoverMissing;

    public string ShareCoverNewerPartFormat => Resources.ShareCoverNewerPartFormat;

    public string ShareCoverHint => Resources.ShareCoverHint;

    public string ShareCoverOwn => Resources.ShareCoverOwn;

    public string ShareCoverLeaveOut => Resources.ShareCoverLeaveOut;

    public string ShareCoverLeftOut => Resources.ShareCoverLeftOut;

    public string ShareCoverUseDrawn => Resources.ShareCoverUseDrawn;

    public string ShareCoverRowName => Resources.ShareCoverRowName;

    public string ShareOtherFields => Resources.ShareOtherFields;

    public string ShareEditAll => Resources.ShareEditAll;

    public string ShareBackToSteps => Resources.ShareBackToSteps;

    public string ShareEdit => Resources.ShareEdit;

    public string ShareChange => Resources.ShareChange;

    public string ShareSummaryNoMods => Resources.ShareSummaryNoMods;

    public string ShareHostChoiceHeading => Resources.ShareHostChoiceHeading;

    public string ShareNoHostVehicle => Resources.ShareNoHostVehicle;

    public string ShareNoHostSave => Resources.ShareNoHostSave;

    public string ShareSaveZipInstead => Resources.ShareSaveZipInstead;

    public string ShareSaveZipInsteadHint => Resources.ShareSaveZipInsteadHint;

    public string ShareWaitingForApproval => Resources.ShareWaitingForApproval;

    public string ShareOpenPageAgain => Resources.ShareOpenPageAgain;

    public string ShareCopyCode => Resources.ShareCopyCode;

    public string ShareManageHeading => Resources.ShareManageHeading;

    public string ShareManageDoneHint => Resources.ShareManageDoneHint;

    public string ShareNewVersionButton => Resources.ShareNewVersionButton;

    public string ShareManageMaybeYoursHeading => Resources.ShareManageMaybeYoursHeading;

    public string ShareAsNewListingInstead => Resources.ShareAsNewListingInstead;

    public string ShareDoneLaterHint => Resources.ShareDoneLaterHint;

    public string ShareManageChange => Resources.ShareManageChange;

    public string ShareManageTakeDown => Resources.ShareManageTakeDown;

    public string ShareManageChangeHint => Resources.ShareManageChangeHint;

    public string ShareManageNoChange => Resources.ShareManageNoChange;

    public string ShareManageSend => Resources.ShareManageSend;

    public string ShareTakeDownChoose => Resources.ShareTakeDownChoose;

    public string ShareTakeDownPlaceholder => Resources.ShareTakeDownPlaceholder;

    public string ShareTakeDownButton => Resources.ShareTakeDownButton;

    public string ShareTakeDownNoVersion => Resources.ShareTakeDownNoVersion;

    public string ShareDoneNow => Resources.ShareDoneNow;

    public string ShareOpenPage => Resources.ShareOpenPage;

    public string ShareDoneNewListing => Resources.ShareDoneNewListing;

    public string ShareDoneNewVersion => Resources.ShareDoneNewVersion;

    public string ShareTechnicalDetails => Resources.ShareTechnicalDetails;

    public string ShareShowRequest => Resources.ShareShowRequest;

    public string ShareVersionHint => Resources.ShareVersionHint;

    public string ShareVersionInvalid => Resources.ShareVersionInvalid;

    public string ShareChannelHint => Resources.ShareChannelHint;

    public string ShareIsDifferentVehicle => Resources.ShareIsDifferentVehicle;

    public string ShareIsDifferentSave => Resources.ShareIsDifferentSave;

    public string ShareFolderCheckVehicle => Resources.ShareFolderCheckVehicle;

    public string ShareFolderCheckSave => Resources.ShareFolderCheckSave;

    public string ShareRenameAndCheck => Resources.ShareRenameAndCheck;

    public string ShareBackToDescription => Resources.ShareBackToDescription;

    public string ListingShareHeading => Resources.ListingShareHeading;

    public string ListingShareIntro => Resources.ListingShareIntro;

    public string ListingShareIdHint => Resources.ListingShareIdHint;

    public string ListingShareDependenciesHint => Resources.ListingShareDependenciesHint;

    public string ListingShareGameMaxHint => Resources.ListingShareGameMaxHint;

    public string ListingShareDependencyRequired => Resources.ListingShareDependencyRequired;

    public string ListingShareDependencyOptional => Resources.ListingShareDependencyOptional;

    public string ListingShareDependencyConflict => Resources.ListingShareDependencyConflict;

    public string ListingShareHint => Resources.ListingShareHint;

    public string ListingShareArchiveHeading => Resources.ListingShareArchiveHeading;

    public string ListingShareArchiveIntro => Resources.ListingShareArchiveIntro;

    public string ListingShareArchiveHint => Resources.ListingShareArchiveHint;

    public string ListingShareExtraFiles => Resources.ListingShareExtraFiles;

    public string ListingShareSaveArchive => Resources.ListingShareSaveArchive;

    public string ListingShareArchiveFileType => Resources.ListingShareArchiveFileType;

    public string ListingShareHostWriting => Resources.ListingShareHostWriting;

    public string ListingShareHostCopyCode => Resources.ListingShareHostCopyCode;

    public string ListingShareHostPublishing => Resources.ListingShareHostPublishing;

    public string ListingShareHostVersion => Resources.ListingShareHostVersion;

    public string ListingShareHostPublish => Resources.ListingShareHostPublish;

    public string ListingShareKindPart => Resources.ListingShareKindPart;

    public string ListingShareKindSubstance => Resources.ListingShareKindSubstance;

    public string ListingShareKindCharacter => Resources.ListingShareKindCharacter;

    public string ListingShareKindBody => Resources.ListingShareKindBody;

    public string ListingShareKindSystem => Resources.ListingShareKindSystem;

    public string ListingUseGameMin => Resources.ListingUseGameMin;

    public string ListingUsesLoader => Resources.ListingUsesLoader;

    public string ListingLoaderId => Resources.ListingLoaderId;

    public string ListingLoaderMin => Resources.ListingLoaderMin;

    public string ListingLoaderMax => Resources.ListingLoaderMax;

    public string ListingLoaderMaxHint => Resources.ListingLoaderMaxHint;

    public string ListingPack => Resources.ListingPack;

    public string ListingPackVersion => Resources.ListingPackVersion;

    public string ListingPackVersionHint => Resources.ListingPackVersionHint;

    public string ListingReleasedAt => Resources.ListingReleasedAt;

    public string ListingReleasedAtHint => Resources.ListingReleasedAtHint;

    public string ListingChangelog => Resources.ListingChangelog;

    public string ListingChangelogHint => Resources.ListingChangelogHint;

    public string ListingMembers => Resources.ListingMembers;

    public string ListingMembersHint => Resources.ListingMembersHint;

    public string ListingSearchMembers => Resources.ListingSearchMembers;

    public string ListingSearchVehicles => Resources.ListingSearchVehicles;

    public string ListingSearchSaves => Resources.ListingSearchSaves;

    public string ListingMemberTypeAdd => Resources.ListingMemberTypeAdd;

    public string ListingAddMember => Resources.ListingAddMember;

    public string ListingMemberTypeMods => Resources.ListingMemberTypeMods;

    public string ListingMemberTypeVehicles => Resources.ListingMemberTypeVehicles;

    public string ListingMemberTypeSaves => Resources.ListingMemberTypeSaves;

    public string ListingMemberVehicle => Resources.ListingMemberVehicle;

    public string ListingMemberSave => Resources.ListingMemberSave;

    public string ListingMemberRelease => Resources.ListingMemberRelease;

    public string ListingMemberRulesHint => Resources.ListingMemberRulesHint;

    public string ListingAddMissingDependencies => Resources.ListingAddMissingDependencies;

    public string ListingAddMissingDependenciesHint => Resources.ListingAddMissingDependenciesHint;

    public string ListingMissingDependenciesTitle => Resources.ListingMissingDependenciesTitle;

    public string ListingCopyForumList => Resources.ListingCopyForumList;

    public string ListingDependenciesHint => Resources.ListingDependenciesHint;

    public string ListingAddDependency => Resources.ListingAddDependency;

    public string ListingDependencyKind => Resources.ListingDependencyKind;

    public string ListingDependencyMin => Resources.ListingDependencyMin;

    public string ListingDependencyMax => Resources.ListingDependencyMax;

    public string ListingDependencyKindRequired => Resources.ListingDependencyKindRequired;

    public string ListingDependencyKindOptional => Resources.ListingDependencyKindOptional;

    public string ListingDependencyKindRecommends => Resources.ListingDependencyKindRecommends;

    public string ListingDependencyKindSuggests => Resources.ListingDependencyKindSuggests;

    public string ListingDependencyKindConflict => Resources.ListingDependencyKindConflict;

    public string ListingNeedsNewest => Resources.ListingNeedsNewest;

    public string ListingNeedsNewestHint => Resources.ListingNeedsNewestHint;

    public string ListingSearchDependencies => Resources.ListingSearchDependencies;

    public string ListingAddBounds => Resources.ListingAddBounds;

    public string ListingReadArchive => Resources.ListingReadArchive;

    public string ListingReadArchiveHint => Resources.ListingReadArchiveHint;

    public string ListingDeclaredNeedsHost => Resources.ListingDeclaredNeedsHost;

    public string ListingRemove => Resources.ListingRemove;

    public string ListingMoreTags => Resources.ListingMoreTags;

    public string ListingMoreTagsHint => Resources.ListingMoreTagsHint;

    public string FormatListingMoreTagsStored(string tags)
        => string.Format(CultureInfo.CurrentCulture, Resources.ListingMoreTagsStoredFormat, tags);

    public string FormatListingTagInvalid(string entry)
        => string.Format(CultureInfo.CurrentCulture, Resources.ListingTagInvalidFormat, entry);

    public string ListingIcon => Resources.ListingIcon;

    public string ListingIconHint => Resources.ListingIconHint;

    public string ListingAddIcon => Resources.ListingAddIcon;

    public string ListingDescriptionImages => Resources.ListingDescriptionImages;

    public string ListingAddImage => Resources.ListingAddImage;

    public string ListingImageUrl => Resources.ListingImageUrl;

    public string ListingImageUrlHint => Resources.ListingImageUrlHint;

    public string ListingChooseFile => Resources.ListingChooseFile;

    public string ListingMeasure => Resources.ListingMeasure;

    public string ListingMeasureHint => Resources.ListingMeasureHint;

    public string ListingImageChangedOnlySha => Resources.ListingImageChangedOnlySha;

    public string ListingImageUseNew => Resources.ListingImageUseNew;

    public string ListingImageUseNewHint => Resources.ListingImageUseNewHint;

    public string ListingImageUseCommit => Resources.ListingImageUseCommit;

    public string ListingImageBranchUnnamed => Resources.ListingImageBranchUnnamed;

    public string ListingImageFileType => Resources.ListingImageFileType;

    public string ListingImageLicense => Resources.ListingImageLicense;

    public string ListingImageAttribution => Resources.ListingImageAttribution;

    public string ListingImageSource => Resources.ListingImageSource;

    public string ListingImageNotMeasured => Resources.ListingImageNotMeasured;

    public string ListingDeprecated => Resources.ListingDeprecated;

    public string ListingSupersededBy => Resources.ListingSupersededBy;

    public string ListingPreview => Resources.ListingPreview;

    public string ListingPreviewName => Resources.ListingPreviewName;

    public string ListingPreviewAbstract => Resources.ListingPreviewAbstract;

    public string ListingSteps => Resources.ListingSteps;

    public string ListingStepDone => Resources.ListingStepDone;

    public string ListingStepToDo => Resources.ListingStepToDo;

    public string ListingStepOptional => Resources.ListingStepOptional;

    public string ListingStepRecommended => Resources.ListingStepRecommended;

    public string ListingErrorsHeading => Resources.ListingErrorsHeading;

    public string ListingNotesHeading => Resources.ListingNotesHeading;

    public string ListingNoIssues => Resources.ListingNoIssues;

    public string ListingSchemaDownloaded => Resources.ListingSchemaDownloaded;

    public string ListingSchemaCached => Resources.ListingSchemaCached;

    public string ListingSchemaEmbedded => Resources.ListingSchemaEmbedded;

    public string ListingFile => Resources.ListingFile;

    public string ListingCopy => Resources.ListingCopy;

    public string ListingSaveAs => Resources.ListingSaveAs;

    public string ListingFileType => Resources.ListingFileType;

    public string ListingCopyOwnerFile => Resources.ListingCopyOwnerFile;

    public string ListingSaveOwnerFile => Resources.ListingSaveOwnerFile;

    public string ListingOwnerFileType => Resources.ListingOwnerFileType;

    public string ListingOpenPullRequest => Resources.ListingOpenPullRequest;

    public string ListingNewPullRequestText => Resources.ListingNewPullRequestText;

    public string ListingEditPullRequestText => Resources.ListingEditPullRequestText;

    public string ListingFixErrors => Resources.ListingFixErrors;

    public string ListingCopied => Resources.ListingCopied;

    public string ListingOwnerFileCopied => Resources.ListingOwnerFileCopied;

    public string ListingSaveFailed => Resources.ListingSaveFailed;

    public string ListingOpenedWithText => Resources.ListingOpenedWithText;

    public string ListingOpenedPaste => Resources.ListingOpenedPaste;

    public string ListingPublish => Resources.ListingPublish;

    public string ListingUpdatePullRequest => Resources.ListingUpdatePullRequest;

    public string ListingSignInText => Resources.ListingSignInText;

    public string ListingSignIn => Resources.ListingSignIn;

    public string ListingOpenInBrowser => Resources.ListingOpenInBrowser;

    public string ListingOwnershipChecking => Resources.ListingOwnershipChecking;

    public string ListingOwnershipVerified => Resources.ListingOwnershipVerified;

    public string ListingOwnershipSteward => Resources.ListingOwnershipSteward;

    public string ListingOwnershipUnknown => Resources.ListingOwnershipUnknown;

    public string ListingOwnershipPackUnknown => Resources.ListingOwnershipPackUnknown;

    public string ListingOwnershipFirstClaim => Resources.ListingOwnershipFirstClaim;

    public string ListingFixNoHost => Resources.ListingFixNoHost;

    public string ListingFixShareHost => Resources.ListingFixShareHost;

    public string ListingOpenRepository => Resources.ListingOpenRepository;

    public string ListingOpenSpaceDock => Resources.ListingOpenSpaceDock;

    public string ListingOpenYourPullRequest => Resources.ListingOpenYourPullRequest;

    public string ListingCheckAgain => Resources.ListingCheckAgain;

    public string ListingForkMissing => Resources.ListingForkMissing;

    public string ListingMakeFork => Resources.ListingMakeFork;

    public string ListingAllowOnFork => Resources.ListingAllowOnFork;

    public string ListingSyncFork => Resources.ListingSyncFork;

    public string ListingStepFindPullRequest => Resources.ListingStepFindPullRequest;

    public string ListingStepFork => Resources.ListingStepFork;

    public string ListingStepBranch => Resources.ListingStepBranch;

    public string ListingStepCommit => Resources.ListingStepCommit;

    public string ListingStepPullRequest => Resources.ListingStepPullRequest;

    public string ListingErrorSignedOut => Resources.ListingErrorSignedOut;

    public string ListingErrorNetwork => Resources.ListingErrorNetwork;

    public string ListingErrorNoChange => Resources.ListingErrorNoChange;

    public string ListingWhatPullRequests => Resources.ListingWhatPullRequests;

    public string ListingWhatFork => Resources.ListingWhatFork;

    public string ListingWhatBranch => Resources.ListingWhatBranch;

    public string ListingWhatFile => Resources.ListingWhatFile;

    public string ListingWhatPackOwner => Resources.ListingWhatPackOwner;

    public string ListingWhatPullRequest => Resources.ListingWhatPullRequest;

    public string ListingWhatStatus => Resources.ListingWhatStatus;

    public string ListingRefresh => Resources.ListingRefresh;

    public string ListingStateRunning => Resources.ListingStateRunning;

    public string ListingStateMerging => Resources.ListingStateMerging;

    public string ListingStateSteward => Resources.ListingStateSteward;

    public string ListingStateRejected => Resources.ListingStateRejected;

    public string ListingStateNoVerdict => Resources.ListingStateNoVerdict;

    public string ListingStateMerged => Resources.ListingStateMerged;

    public string ListingStateClosed => Resources.ListingStateClosed;

    public string ListingFollowSignedOut => Resources.ListingFollowSignedOut;

    public string InstallAnyway => Resources.InstallAnyway;

    public string FormatInstallAlsoAdds(string mods)
        => string.Format(CultureInfo.CurrentCulture, Resources.InstallAlsoAddsFormat, mods);

    public string FormatInstallAlsoAddsMore(string mods, int more)
        => string.Format(CultureInfo.CurrentCulture, Resources.InstallAlsoAddsMoreFormat, mods, more);

    public string FormatInstallStepsFor(string content)
        => string.Format(CultureInfo.CurrentCulture, Resources.InstallStepsForFormat, content);

    public string InstallStepsDismiss => Resources.InstallStepsDismiss;

    public string FormatInstalledWhere(string name)
        => string.Format(CultureInfo.CurrentCulture, Resources.InstalledWhereFormat, name);

    public string FormatInstalledStart(string instance)
        => string.Format(CultureInfo.CurrentCulture, Resources.InstalledStartFormat, instance);

    public string InstalledVehicleMenu => Resources.InstalledVehicleMenu;

    public string FormatInstalledVehiclePick(string name)
        => string.Format(CultureInfo.CurrentCulture, Resources.InstalledVehiclePickFormat, name);

    public string InstalledSaveMenu => Resources.InstalledSaveMenu;

    public string FormatInstalledSavePick(string name)
        => string.Format(CultureInfo.CurrentCulture, Resources.InstalledSavePickFormat, name);

    public string InstallChoicesRecommended => Resources.InstallChoicesRecommended;

    public string InstallChoicesSuggested => Resources.InstallChoicesSuggested;

    public string InstallChoicesRecommendedHint => Resources.InstallChoicesRecommendedHint;

    public string InstallChoicesSuggestedHint => Resources.InstallChoicesSuggestedHint;

    public string UpdateAnyway => Resources.UpdateAnyway;

    public string FormatUpdateAllTitle(int count, string instanceName)
        => count == 1
            ? string.Format(CultureInfo.CurrentCulture, Resources.UpdateAllTitleOneFormat, instanceName)
            : string.Format(CultureInfo.CurrentCulture, Resources.UpdateAllTitleFormat, count, instanceName);

    public string FormatUpdateAllTitleNoCount(string instanceName)
        => string.Format(CultureInfo.CurrentCulture, Resources.UpdateAllTitleNoCountFormat, instanceName);

    public string FormatUpdateAllTitleWithRecorded(string instanceName)
        => string.Format(CultureInfo.CurrentCulture, Resources.UpdateAllTitleWithRecordedFormat, instanceName);

    public string FormatUpdateAllConfirm(int count)
        => count == 1
            ? Resources.UpdateAllConfirmOne
            : string.Format(CultureInfo.CurrentCulture, Resources.UpdateAllConfirmFormat, count);

    public string FormatUpdateAllConfirmAnyway(int count)
        => count == 1
            ? Resources.UpdateAllConfirmAnywayOne
            : string.Format(CultureInfo.CurrentCulture, Resources.UpdateAllConfirmAnywayFormat, count);

    public string UpdateAllListHeading => Resources.UpdateAllListHeading;

    public string UpdateAllListHint => Resources.UpdateAllListHint;

    public string UpdateAllRecordedHeading => Resources.UpdateAllRecordedHeading;

    public string UpdateAllNew => Resources.UpdateAllNew;

    public string UpdateAllOlder => Resources.UpdateAllOlder;

    public string FormatUpdateAllVersionChange(string from, string to)
        => string.Format(CultureInfo.CurrentCulture, Resources.UpdateAllVersionChangeFormat, from, to);

    public string FormatUpdateAllShowChanges(string name)
        => string.Format(CultureInfo.CurrentCulture, Resources.UpdateAllShowChangesFormat, name);

    public string FormatUpdateAllHideChanges(string name)
        => string.Format(CultureInfo.CurrentCulture, Resources.UpdateAllHideChangesFormat, name);

    public string UpdateAllMoreMods => Resources.UpdateAllMoreMods;

    public string UpdateAllChooseMod => Resources.UpdateAllChooseMod;

    public string UpdateAllNoNotes => Resources.UpdateAllNoNotes;

    public string UpdateAllChooseFirst => Resources.UpdateAllChooseFirst;

    public string UpdateChecking => Resources.UpdateChecking;

    public string UpdateNothingFound => Resources.UpdateNothingFound;

    public string ContentUpdate => Resources.ContentUpdate;

    public string InstallInstanceMissing => Resources.InstallInstanceMissing;

    public string FormatInstallKeptBuildUnavailable(string build, string folder)
        => string.Format(CultureInfo.CurrentCulture, Resources.InstallKeptBuildUnavailableFormat, build, folder);

    public string ModalCreateInstanceTitle => Resources.ModalCreateInstanceTitle;

    public string ModalRenameInstanceTitle => Resources.ModalRenameInstanceTitle;

    public string ModalDeleteInstanceTitle => Resources.ModalDeleteInstanceTitle;

    public string FormatModalDeleteInstanceText(string name)
        => string.Format(CultureInfo.CurrentCulture, Resources.ModalDeleteInstanceTextFormat, name);

    public string FormatModalDeleteInstanceKeptBuild(string build, string size)
        => string.Format(CultureInfo.CurrentCulture, Resources.ModalDeleteInstanceKeptBuildFormat, build, size);

    public string FormatModalDeleteInstanceScreenshots(int count)
        => FormatCount(count, Resources.ModalDeleteInstanceScreenshotsOne, Resources.ModalDeleteInstanceScreenshotsFormat);

    public string ModalDeleteInstanceKeepScreenshots => Resources.ModalDeleteInstanceKeepScreenshots;

    public string FormatModalDeleteInstanceKeepScreenshotsTip(string folder)
        => string.Format(CultureInfo.CurrentCulture, Resources.ModalDeleteInstanceKeepScreenshotsTipFormat, folder);

    public string ModalKeepGameBuildTitle => Resources.ModalKeepGameBuildTitle;

    public string ModalAddGameBuildTitle => Resources.ModalAddGameBuildTitle;

    public string FormatModalKeepGameBuildText(string build, string size, string folder, string instanceName)
        => string.Format(CultureInfo.CurrentCulture, Resources.ModalKeepGameBuildTextFormat, build, size, folder, instanceName);

    public string FormatModalKeepGameBuildShared(string build, string folder, string instanceName)
        => string.Format(CultureInfo.CurrentCulture, Resources.ModalKeepGameBuildSharedFormat, build, folder, instanceName);

    public string FormatModalAddGameBuildText(string build, string size, string source, string folder)
        => string.Format(CultureInfo.CurrentCulture, Resources.ModalAddGameBuildTextFormat, build, size, source, folder);

    public string FormatModalAddGameBuildShared(string build, string folder)
        => string.Format(CultureInfo.CurrentCulture, Resources.ModalAddGameBuildSharedFormat, build, folder);

    public string FormatModalKeepGameBuildFolder(string folder)
        => string.Format(CultureInfo.CurrentCulture, Resources.ModalKeepGameBuildFolderFormat, folder);

    public string FormatModalAddGameBuildSource(string folder)
        => string.Format(CultureInfo.CurrentCulture, Resources.ModalAddGameBuildSourceFormat, folder);

    public string FormatModalKeepGameBuildIncompatible(int count, int total, string build)
        => string.Format(CultureInfo.CurrentCulture, Resources.ModalKeepGameBuildIncompatibleFormat, count, total, build);

    public string FormatModalKeepGameBuildFreeSpace(string size)
        => string.Format(CultureInfo.CurrentCulture, Resources.ModalKeepGameBuildFreeSpaceFormat, size);

    public string FormatModalKeepGameBuildFreeSpaceDrive(string size, string drive)
        => string.Format(CultureInfo.CurrentCulture, Resources.ModalKeepGameBuildFreeSpaceDriveFormat, size, drive);

    public string ModalKeepGameBuildPopupNote => Resources.ModalKeepGameBuildPopupNote;

    public string ModalKeepGameBuildConfirm => Resources.ModalKeepGameBuildConfirm;

    public string ModalKeepGameBuildChecking => Resources.ModalKeepGameBuildChecking;

    public string FormatKeepGameBuildAlreadyKept(string build)
        => string.Format(CultureInfo.CurrentCulture, Resources.KeepGameBuildAlreadyKeptFormat, build);

    public string KeepGameBuildNoGame => Resources.KeepGameBuildNoGame;

    public string KeepGameBuildNotAGame => Resources.KeepGameBuildNotAGame;

    public string KeepGameBuildWineWrapper => Resources.KeepGameBuildWineWrapper;

    public string KeepGameBuildWindowsBuild => Resources.KeepGameBuildWindowsBuild;

    public string FormatKeepGameBuildFolderTaken(string folder)
        => string.Format(CultureInfo.CurrentCulture, Resources.KeepGameBuildFolderTakenFormat, folder);

    public string KeepGameBuildLibraryInsideGame => Resources.KeepGameBuildLibraryInsideGame;

    public string FormatKeepGameBuildNotEnoughSpace(string needed, string margin, string free)
        => string.Format(CultureInfo.CurrentCulture, Resources.KeepGameBuildNotEnoughSpaceFormat, needed, margin, free);

    public string KeepGameBuildDriveFull => Resources.KeepGameBuildDriveFull;

    public string FormatKeepGameBuildFolderLink(string link)
        => string.Format(CultureInfo.CurrentCulture, Resources.KeepGameBuildFolderLinkFormat, link);

    public string FormatKeepGameBuildFolderSourceLink(string link)
        => string.Format(CultureInfo.CurrentCulture, Resources.KeepGameBuildFolderSourceLinkFormat, link);

    public string FormatKeepGameBuildBuildChanged(string build)
        => string.Format(CultureInfo.CurrentCulture, Resources.KeepGameBuildBuildChangedFormat, build);

    public string ModalUseCurrentGameBuildTitle => Resources.ModalUseCurrentGameBuildTitle;

    public string FormatModalUseCurrentGameBuildText(string instanceName, string build, string keptBuild)
        => string.Format(CultureInfo.CurrentCulture, Resources.ModalUseCurrentGameBuildTextFormat, instanceName, build, keptBuild);

    public string FormatModalUseCurrentGameBuildMissingText(string instanceName, string build, string keptBuild)
        => string.Format(CultureInfo.CurrentCulture, Resources.ModalUseCurrentGameBuildMissingTextFormat, instanceName, build, keptBuild);

    public string FormatModalUseCurrentGameBuildFit(int fitting, int total, string build)
        => string.Format(CultureInfo.CurrentCulture, Resources.ModalUseCurrentGameBuildFitFormat, fitting, total, build);

    public string FormatModalUseCurrentGameBuildIncompatibleNote(string build)
        => string.Format(CultureInfo.CurrentCulture, Resources.ModalUseCurrentGameBuildIncompatibleNoteFormat, build);

    public string FormatModalUseCurrentGameBuildOlder(string build, string keptBuild)
        => string.Format(CultureInfo.CurrentCulture, Resources.ModalUseCurrentGameBuildOlderFormat, build, keptBuild);

    public string ModalUseCurrentGameBuildBackingUp => Resources.ModalUseCurrentGameBuildBackingUp;

    public string FormatModalUseCurrentGameBuildBackupFailed(string reason)
        => string.Format(CultureInfo.CurrentCulture, Resources.ModalUseCurrentGameBuildBackupFailedFormat, reason);

    public string ModalUseCurrentGameBuildConfirm => Resources.ModalUseCurrentGameBuildConfirm;

    public string ModalUseCurrentGameBuildChecking => Resources.ModalUseCurrentGameBuildChecking;

    public string FormatToastUsesCurrentGameBuild(string instanceName, string build)
        => string.Format(CultureInfo.CurrentCulture, JoinKsaAndBuild(Resources.ToastUsesCurrentGameBuildFormat), instanceName, build);

    public string FormatKeepGameBuildFolderChanged(string build)
        => string.Format(CultureInfo.CurrentCulture, Resources.KeepGameBuildFolderChangedFormat, build);

    public string FormatKeepGameBuildChangedDuringCopy(string build)
        => string.Format(CultureInfo.CurrentCulture, Resources.KeepGameBuildChangedDuringCopyFormat, build);

    public string FormatKeepGameBuildFolderChangedDuringCopy(string build)
        => string.Format(CultureInfo.CurrentCulture, Resources.KeepGameBuildFolderChangedDuringCopyFormat, build);

    public string ModalInstanceExplanation => Resources.ModalInstanceExplanation;

    public string ModalNameRequired => Resources.ModalNameRequired;

    public string ModalNameTaken => Resources.ModalNameTaken;

    public string ModalNameLabel => Resources.ModalNameLabel;

    public string ModalLaunchArgumentsLabel => Resources.ModalLaunchArgumentsLabel;

    public string ModalLaunchArgumentsHint => Resources.ModalLaunchArgumentsHint;

    public string ModalLaunchArgumentsNone => Resources.ModalLaunchArgumentsNone;

    public string ModalClose => Resources.ModalClose;

    public string SettingsGeneral => Resources.SettingsGeneral;

    public string SettingsAbout => Resources.SettingsAbout;

    public string SettingsHelp => Resources.SettingsHelp;

    public string AboutVersion => Resources.AboutVersion;

    public string AboutRuntime => Resources.AboutRuntime;

    public string AboutSystem => Resources.AboutSystem;

    public string AboutGame => Resources.AboutGame;

    public string AboutContentIndex => Resources.AboutContentIndex;

    public string AboutTranslationFiles => Resources.AboutTranslationFiles;

    public string AboutIndexNotDownloaded => Resources.AboutIndexNotDownloaded;

    public string AboutOpenBoreaLog => Resources.AboutOpenBoreaLog;

    public string AboutOpenLogFolder => Resources.AboutOpenLogFolder;

    public string AboutCopyDiagnostics => Resources.AboutCopyDiagnostics;

    public string AboutWhatsNew => Resources.AboutWhatsNew;

    public string AboutCopyPath => Resources.AboutCopyPath;

    public string AboutFolders => Resources.AboutFolders;

    public string AboutOpenBoreaFolder => Resources.AboutOpenBoreaFolder;

    public string AboutOpenInstancesFolder => Resources.AboutOpenInstancesFolder;

    public string AboutCopied => Resources.AboutCopied;

    public string AboutLinks => Resources.AboutLinks;

    public string AboutSourceCode => Resources.AboutSourceCode;

    public string AboutReportBug => Resources.AboutReportBug;

    public string AboutReleases => Resources.AboutReleases;

    public string AboutCommunity => Resources.AboutCommunity;

    public string AboutDiscord => Resources.AboutDiscord;

    public string AboutCredits => Resources.AboutCredits;

    public string AboutTranslators => Resources.AboutTranslators;

    public string AboutTranslatorNotListed => Resources.AboutTranslatorNotListed;

    public string AboutOriginalRepository => Resources.AboutOriginalRepository;

    public string AboutCreditsHint => Resources.AboutCreditsHint;

    public string AboutOpenNotices => Resources.AboutOpenNotices;

    public string AboutNoticesMissing => Resources.AboutNoticesMissing;

    public string HelpAsk => Resources.HelpAsk;

    public string HelpReportHint => Resources.HelpReportHint;

    public string HelpForums => Resources.HelpForums;

    public string HelpFacts => Resources.HelpFacts;


    public string ContentLoaderHint => Resources.ContentLoaderHint;

    public string LinkForum => Resources.LinkForum;

    public string LinkRepository => Resources.LinkRepository;

    public string LinkBugTracker => Resources.LinkBugTracker;

    public string LinkHomepage => Resources.LinkHomepage;

    public string LinkDiscussions => Resources.LinkDiscussions;

    public string ContentTabDescription => Resources.ContentTabDescription;

    public string ContentTabDependencies => Resources.ContentTabDependencies;

    public string ContentTabNeedsMods => Resources.ContentTabNeedsMods;

    public string ContentTabVersions => Resources.ContentTabVersions;

    public string FormatContentDependenciesOf(string version)
        => string.Format(CultureInfo.CurrentCulture, Resources.ContentDependenciesOfFormat, version);

    public string ContentDependenciesNoRelease => Resources.ContentDependenciesNoRelease;

    public string ContentNoDependencies => Resources.ContentNoDependencies;

    public string FormatContentDependencyLoader(string loader, string bounds)
        => string.Format(CultureInfo.CurrentCulture, Resources.ContentDependencyLoaderFormat, loader, bounds);

    public string ContentDependencyRequired => Resources.ContentDependencyRequired;

    public string ContentDependencyRequiredHint => Resources.ContentDependencyRequiredHint;

    public string ContentDependencyRequiredItemHint => Resources.ContentDependencyRequiredItemHint;

    public string ContentDependencyAnyOf => Resources.ContentDependencyAnyOf;

    public string ContentDependencyAnyOfHint => Resources.ContentDependencyAnyOfHint;

    public string ContentDependencyAnyOfItemHint => Resources.ContentDependencyAnyOfItemHint;

    public string ContentDependencyConflicts => Resources.ContentDependencyConflicts;

    public string ContentDependencyConflictsHint => Resources.ContentDependencyConflictsHint;

    public string ContentDependencyRecommended => Resources.ContentDependencyRecommended;

    public string ContentDependencyRecommendedHint => Resources.ContentDependencyRecommendedHint;

    public string ContentDependencyRecommendedItemHint => Resources.ContentDependencyRecommendedItemHint;

    public string ContentDependencySuggested => Resources.ContentDependencySuggested;

    public string ContentDependencySuggestedHint => Resources.ContentDependencySuggestedHint;

    public string ContentDependencyOptional => Resources.ContentDependencyOptional;

    public string ContentDependencyOptionalHint => Resources.ContentDependencyOptionalHint;

    public string ContentDependencyOptionalItemHint => Resources.ContentDependencyOptionalItemHint;

    public string ContentDependencyOther => Resources.ContentDependencyOther;

    public string ContentDependencyOtherHint => Resources.ContentDependencyOtherHint;

    public string ContentDependencyRequiredBy => Resources.ContentDependencyRequiredBy;

    public string ContentDependencyRequiredByHint => Resources.ContentDependencyRequiredByHint;

    public string FormatContentDependencyRequiredByShowAll(int count)
        => string.Format(CultureInfo.CurrentCulture, Resources.ContentDependencyRequiredByShowAllFormat, count);

    public string ContentDependencyRequiredByShowInstalled => Resources.ContentDependencyRequiredByShowInstalled;

    public string ContentDependencyRequiredByNoneInstalled => Resources.ContentDependencyRequiredByNoneInstalled;

    public string ContentDependencyOneOf => Resources.ContentDependencyOneOf;

    public string FormatContentDependencyMin(string low)
        => string.Format(CultureInfo.CurrentCulture, Resources.ContentDependencyMinFormat, low);

    public string FormatContentDependencyMax(string high)
        => string.Format(CultureInfo.CurrentCulture, Resources.ContentDependencyMaxFormat, high);

    public string FormatContentDependencyRange(string low, string high)
        => string.Format(CultureInfo.CurrentCulture, Resources.ContentDependencyRangeFormat, low, high);

    public string FormatContentDependencyInstalled(string version)
        => string.Format(CultureInfo.CurrentCulture, Resources.ContentDependencyInstalledFormat, version);

    public string FormatContentDependencyDisabled(string version)
        => string.Format(CultureInfo.CurrentCulture, Resources.ContentDependencyDisabledFormat, version);

    public string ContentDependencyNotInstalled => Resources.ContentDependencyNotInstalled;

    public string ContentDependencyNotInIndex => Resources.ContentDependencyNotInIndex;

    public string ContentCompatibility => Resources.ContentCompatibility;

    public string FormatContentFileBuild(string build)
        => string.Format(CultureInfo.CurrentCulture, Resources.ContentFileBuildFormat, build);

    public string CompatibilityCompatible => Resources.CompatibilityCompatible;

    public string CompatibilityIncompatible => Resources.CompatibilityIncompatible;

    public string CompatibilityUnknown => Resources.CompatibilityUnknown;

    public string ContentLinks => Resources.ContentLinks;

    public string ContentCopyLink => Resources.ContentCopyLink;

    public string ContentLinkCopied => Resources.ContentLinkCopied;

    public string ContentReport => Resources.ContentReport;

    public string ContentReportTakedown => Resources.ContentReportTakedown;

    public string ContentReportTakedownHint => Resources.ContentReportTakedownHint;

    public string ContentReportDispute => Resources.ContentReportDispute;

    public string ContentReportDisputeHint => Resources.ContentReportDisputeHint;

    public string ContentTags => Resources.ContentTags;

    public string ContentAuthor => Resources.ContentAuthor;

    public string ContentDetails => Resources.ContentDetails;

    public string ContentIconCredit => Resources.ContentIconCredit;

    public string ContentIconSource => Resources.ContentIconSource;

    public string ContentAdd => Resources.ContentAdd;

    public string ContentVersionHeader => Resources.ContentVersionHeader;

    public string ContentChannelHeader => Resources.ContentChannelHeader;

    public string ContentGameVersionHeader => Resources.ContentGameVersionHeader;

    public string ContentPublishedHeader => Resources.ContentPublishedHeader;

    public string ContentDownloadSize => Resources.ContentDownloadSize;

    public string PreviewPanelName => Resources.PreviewPanelName;

    public string PreviewControlsTitle => Resources.PreviewControlsTitle;

    public string PreviewControlTurn => Resources.PreviewControlTurn;

    public string PreviewControlZoom => Resources.PreviewControlZoom;

    public string PreviewControlMove => Resources.PreviewControlMove;

    public string PreviewControlFrame => Resources.PreviewControlFrame;

    public string PreviewInputLeftRightDrag => Resources.PreviewInputLeftRightDrag;

    public string PreviewInputArrowKeys => Resources.PreviewInputArrowKeys;

    public string PreviewInputMiddleDrag => Resources.PreviewInputMiddleDrag;

    public string PreviewInputShiftWheel => Resources.PreviewInputShiftWheel;

    public string PreviewInputZoomKeys => Resources.PreviewInputZoomKeys;

    public string PreviewInputWheel => Resources.PreviewInputWheel;

    public string PreviewInputMoveKeys => Resources.PreviewInputMoveKeys;

    public string PreviewInputFrameKey => Resources.PreviewInputFrameKey;

    public string PreviewInputHome => Resources.PreviewInputHome;

    public string PreviewInputDoubleClick => Resources.PreviewInputDoubleClick;

    public string PreviewShow => Resources.PreviewShow;

    public string FormatPreviewShowSize(string size)
        => string.Format(CultureInfo.CurrentCulture, Resources.PreviewShowSizeFormat, size);

    public string PreviewIdle => Resources.PreviewIdle;

    public string PreviewNoGameFolder => Resources.PreviewNoGameFolder;

    public string PreviewGameFolderInvalid => Resources.PreviewGameFolderInvalid;

    public string PreviewNewerPartFormat => Resources.PreviewNewerPartFormat;

    public string PreviewVehicleDamaged => Resources.PreviewVehicleDamaged;

    public string FormatPreviewFailed(string message)
        => string.Format(CultureInfo.CurrentCulture, Resources.PreviewFailedFormat, message);

    public string PreviewCancelled => Resources.PreviewCancelled;

    public string PreviewStageFetchingVehicle => Resources.PreviewStageFetchingVehicle;

    public string PreviewStageReadingParts => Resources.PreviewStageReadingParts;

    public string PreviewStageFetchingMods => Resources.PreviewStageFetchingMods;

    public string PreviewStageBuildingModel => Resources.PreviewStageBuildingModel;

    public string PreviewStageLoadingTextures => Resources.PreviewStageLoadingTextures;

    public string PreviewResetView => Resources.PreviewResetView;

    public string PreviewSavePicture => Resources.PreviewSavePicture;

    public string PreviewSavePictureTip => Resources.PreviewSavePictureTip;

    public string PreviewPictureFileType => Resources.PreviewPictureFileType;

    public string PreviewPictureFailed => Resources.PreviewPictureFailed;

    public string FormatPreviewFactParts(int count)
        => string.Format(CultureInfo.CurrentCulture, Resources.PreviewFactPartsFormat, count);

    public string FormatPreviewFactStages(int count)
        => string.Format(CultureInfo.CurrentCulture, Resources.PreviewFactStagesFormat, count);

    public string PreviewExpandView => Resources.PreviewExpandView;

    public string PreviewCollapseView => Resources.PreviewCollapseView;

    public string PreviewAttribution => Resources.PreviewAttribution;

    /// <param name="mod">The mod Id and its version, such as "Wings 1.0.0".</param>
    public string FormatPreviewMissingModParts(int count, string mod)
        => count == 1
            ? string.Format(CultureInfo.CurrentCulture, Resources.PreviewMissingModPartOneFormat, mod)
            : string.Format(CultureInfo.CurrentCulture, Resources.PreviewMissingModPartsFormat, count, mod);

    public string FormatPreviewMissingMod(string mod)
        => string.Format(CultureInfo.CurrentCulture, Resources.PreviewMissingModFormat, mod);

    public string FormatPreviewLargeMod(string mod, string size)
        => string.Format(CultureInfo.CurrentCulture, Resources.PreviewLargeModFormat, mod, size);

    public string PreviewLoadParts => Resources.PreviewLoadParts;

    public string FormatPreviewLoadPartsSize(string size)
        => string.Format(CultureInfo.CurrentCulture, Resources.PreviewLoadPartsSizeFormat, size);

    public string FormatPreviewNotices(int count)
        => FormatCount(count, Resources.PreviewNoticesOne, Resources.PreviewNoticesFormat);

    public string FormatPreviewNotice(string kind, string subject)
        => string.Format(CultureInfo.CurrentCulture, Resources.PreviewNoticeFormat, kind, subject);

    public string PreviewNoticeDuplicateId => Resources.PreviewNoticeDuplicateId;

    public string PreviewNoticePatchMod => Resources.PreviewNoticePatchMod;

    public string PreviewNoticeAssetFailed => Resources.PreviewNoticeAssetFailed;

    public string PreviewNoticeUnsupportedTexture => Resources.PreviewNoticeUnsupportedTexture;

    public string PreviewNoticeBudget => Resources.PreviewNoticeBudget;

    public string PreviewNoticeCycle => Resources.PreviewNoticeCycle;

    public string PreviewNoticeMissingSource => Resources.PreviewNoticeMissingSource;

    public string PreviewNoticePlannerFallback => Resources.PreviewNoticePlannerFallback;

    public string ContentSizeHeader => Resources.ContentSizeHeader;

    public string ContentDownloadsHeader => Resources.ContentDownloadsHeader;

    public string ContentSizeOnDisk => Resources.ContentSizeOnDisk;

    public string InstanceSizeToolTip => Resources.InstanceSizeToolTip;

    public string InstanceLoaderTitle => Resources.InstanceLoaderTitle;

    public string InstanceLoaderNone => Resources.InstanceLoaderNone;

    public string InstanceLoaderNotInstalled => Resources.InstanceLoaderNotInstalled;

    public string InstanceLoaderVersionUnknown => Resources.InstanceLoaderVersionUnknown;

    public string InstanceLoaderConflict => Resources.InstanceLoaderConflict;

    public string InstanceLoaderConflictShort => Resources.InstanceLoaderConflictShort;

    public string InstanceLoaderNotInIndex => Resources.InstanceLoaderNotInIndex;

    public string FormatInstanceLoaderModNeeds(string mod, string bounds)
        => string.Format(CultureInfo.CurrentCulture, Resources.InstanceLoaderModNeedsFormat, mod, bounds);

    public string FormatInstanceLoaderBoundsRange(string min, string max)
        => string.Format(CultureInfo.CurrentCulture, Resources.InstanceLoaderBoundsRangeFormat, min, max);

    public string FormatInstanceLoaderBoundsMinimum(string min)
        => string.Format(CultureInfo.CurrentCulture, Resources.InstanceLoaderBoundsMinimumFormat, min);

    public string FormatInstanceLoaderDifferent(string loaders)
        => string.Format(CultureInfo.CurrentCulture, Resources.InstanceLoaderDifferentFormat, loaders);

    public string FormatInstanceLoaderRange(string min, string max)
        => string.Format(CultureInfo.CurrentCulture, Resources.InstanceLoaderRangeFormat, min, max);

    public string FormatInstanceLoaderMinimum(string min)
        => string.Format(CultureInfo.CurrentCulture, Resources.InstanceLoaderMinimumFormat, min);

    public string FormatInstanceLoaderNeededBy(string mods)
        => string.Format(CultureInfo.CurrentCulture, Resources.InstanceLoaderNeededByFormat, mods);

    public string FormatInstanceLoaderInstalled(string version)
        => string.Format(CultureInfo.CurrentCulture, Resources.InstanceLoaderInstalledFormat, version);

    public string FormatInstanceLoaderWrongVersion(string version)
        => string.Format(CultureInfo.CurrentCulture, Resources.InstanceLoaderWrongVersionFormat, version);

    public string FormatInstanceLoaderIncompatible(string version)
        => string.Format(CultureInfo.CurrentCulture, Resources.InstanceLoaderIncompatibleFormat, version);

    public string InstanceLoaderChange => Resources.InstanceLoaderChange;

    public string InstanceLoaderInfo => Resources.InstanceLoaderInfo;

    public string InstanceLoaderAutomatic => Resources.InstanceLoaderAutomatic;

    public string InstanceLoaderPinChoice => Resources.InstanceLoaderPinChoice;

    public string InstanceLoaderSaveAndInstall => Resources.InstanceLoaderSaveAndInstall;

    public string InstanceLoaderMenu => Resources.InstanceLoaderMenu;

    public string FormatInstanceLoaderAutomatic(string version)
        => string.Format(CultureInfo.CurrentCulture, Resources.InstanceLoaderAutomaticFormat, version);

    public string FormatInstanceLoaderPinned(string version)
        => string.Format(CultureInfo.CurrentCulture, Resources.InstanceLoaderPinnedFormat, version);

    public string FormatInstanceLoaderInstall(string version)
        => string.Format(CultureInfo.CurrentCulture, Resources.InstanceLoaderInstallFormat, version);

    public string FormatInstanceLoaderInstalling(string loader)
        => string.Format(CultureInfo.CurrentCulture, Resources.InstanceLoaderInstallingFormat, loader);

    public string FormatInstanceLoaderModalHint(string instanceName)
        => string.Format(CultureInfo.CurrentCulture, Resources.InstanceLoaderModalHintFormat, instanceName);

    public string FormatInstanceLoaderAutomaticTarget(string loader, string version)
        => string.Format(CultureInfo.CurrentCulture, Resources.InstanceLoaderAutomaticTargetFormat, loader, version);

    public string FormatInstanceLoaderAutomaticTargetIncompatible(string loader, string version, string build, string offer)
        => string.Format(CultureInfo.CurrentCulture, Resources.InstanceLoaderAutomaticTargetIncompatibleFormat, loader, version, build, offer);

    public string FormatInstanceLoaderAutomaticTargetIncompatibleNoOffer(string loader, string version, string build)
        => string.Format(CultureInfo.CurrentCulture, Resources.InstanceLoaderAutomaticTargetIncompatibleNoOfferFormat, loader, version, build);

    public string FormatInstanceLoaderAutomaticNotInstalled(string loader, string version)
        => string.Format(CultureInfo.CurrentCulture, Resources.InstanceLoaderAutomaticNotInstalledFormat, loader, version);

    public string FormatInstanceLoaderAutomaticNone(string loader)
        => string.Format(CultureInfo.CurrentCulture, Resources.InstanceLoaderAutomaticNoneFormat, loader);

    public string ContentShowVersions => Resources.ContentShowVersions;

    public string ContentNoDescription => Resources.ContentNoDescription;

    public string ContentInstallSteps => Resources.ContentInstallSteps;

    public string ContentUninstallSteps => Resources.ContentUninstallSteps;

    public string ContentLoadingVersions => Resources.ContentLoadingVersions;

    public string ContentNoVersions => Resources.ContentNoVersions;

    public string ContentNoVersionsInChannel => Resources.ContentNoVersionsInChannel;

    public string FormatContentNoVersionsHidden(string status)
        => string.Format(CultureInfo.CurrentCulture, Resources.ContentNoVersionsHiddenFormat, status);

    public string FormatContentVersionGone(string date)
        => string.Format(CultureInfo.CurrentCulture, Resources.ContentVersionGoneFormat, date);

    public string FormatContentForumsGone(string date)
        => string.Format(CultureInfo.CurrentCulture, Resources.ContentForumsGoneFormat, date);

    public string FormatPackMemberForumsGone(string date)
        => string.Format(CultureInfo.CurrentCulture, Resources.PackMemberForumsGoneFormat, date);

    public string ContentChangelog => Resources.ContentChangelog;

    public string ContentTypeModLoader => Resources.ContentTypeModLoader;

    public string ContentTypeModPack => Resources.ContentTypeModPack;

    public string ContentTypeVehicle => Resources.ContentTypeVehicle;

    public string ContentTypeSave => Resources.ContentTypeSave;

    public string PackMods => Resources.PackMods;

    public string PackNewInstance => Resources.PackNewInstance;

    public string FormatPackCreatesInstance(string instanceName)
        => string.Format(CultureInfo.CurrentCulture, Resources.PackCreatesInstanceFormat, instanceName);

    public string PackUpdate => Resources.PackUpdate;

    public string FormatPackUpdateAvailable(string packName, string version)
        => string.Format(CultureInfo.CurrentCulture, Resources.PackUpdateAvailableFormat, packName, version);

    public string PackUpdateNotNewer => Resources.PackUpdateNotNewer;

    public string FormatPackUpdateAdd(string name, string version)
        => string.Format(CultureInfo.CurrentCulture, Resources.PackUpdateAddFormat, name, version);

    public string FormatPackUpdateChange(string name, string from, string to)
        => string.Format(CultureInfo.CurrentCulture, Resources.PackUpdateChangeFormat, name, from, to);

    public string FormatPackUpdateRemove(string name, string version)
        => string.Format(CultureInfo.CurrentCulture, Resources.PackUpdateRemoveFormat, name, version);

    public string FormatPackUpdateKeep(string name, string version)
        => string.Format(CultureInfo.CurrentCulture, Resources.PackUpdateKeepFormat, name, version);

    public string FormatPackUpdateKeepChange(string name, string from, string to)
        => string.Format(CultureInfo.CurrentCulture, Resources.PackUpdateKeepChangeFormat, name, from, to);

    public string FormatPackUpdatePinned(string name, string version)
        => string.Format(CultureInfo.CurrentCulture, Resources.PackUpdatePinnedFormat, name, version);

    public string FormatPackUpdateDetached(string name)
        => string.Format(CultureInfo.CurrentCulture, Resources.PackUpdateDetachedFormat, name);

    public string PackUpdateNoModChanges => Resources.PackUpdateNoModChanges;

    public string FormatPackUpdateStillInstalled(string names)
        => string.Format(CultureInfo.CurrentCulture, Resources.PackUpdateStillInstalledFormat, names);

    public string PackModHeader => Resources.PackModHeader;

    public string FormatPackMemberInstanceHeader(string instance)
        => string.Format(CultureInfo.CurrentCulture, Resources.PackMemberInstanceHeaderFormat, instance);


    public string PackMemberYanked => Resources.PackMemberYanked;

    public string PackMemberGone => Resources.PackMemberGone;

    public string PackMemberForumsGone => Resources.PackMemberForumsGone;

    public string PackMemberUnlisted => Resources.PackMemberUnlisted;

    public string FormatPackMemberNewer(string version)
        => string.Format(CultureInfo.CurrentCulture, Resources.PackMemberNewerFormat, version);

    public string FormatPackMemberUseNewer(string version, string instance)
        => string.Format(CultureInfo.CurrentCulture, Resources.PackMemberUseNewerFormat, version, instance);

    public string FormatPackMemberUseNewerChip(string version)
        => string.Format(CultureInfo.CurrentCulture, Resources.PackMemberUseNewerChipFormat, version);

    public string FormatPackMemberUseNewerConfirm(string name, string instance, string version)
        => string.Format(CultureInfo.CurrentCulture, Resources.PackMemberUseNewerConfirmFormat, name, instance, version);

    public string PackMemberPinned => Resources.PackMemberPinned;

    /// <summary>"Pinned in Main. Updates leave this mod at 1.1.9."</summary>
    public string FormatPackMemberPinnedIn(string instance, string version)
        => string.Format(CultureInfo.CurrentCulture, Resources.PackMemberPinnedInFormat, instance, version);

    public string FormatPackMemberUseNewerUnpinConfirm(string name, string instance, string version)
        => string.Format(CultureInfo.CurrentCulture, Resources.PackMemberUseNewerUnpinConfirmFormat, name, instance, version);

    public string FormatPackMemberUseNewerUnpinOnlyConfirm(string name, string instance, string version)
        => string.Format(CultureInfo.CurrentCulture, Resources.PackMemberUseNewerUnpinOnlyConfirmFormat, name, instance, version);

    /// <summary>"Back to 1.1.9 in Main"</summary>
    public string FormatPackMemberBackTo(string version, string instance)
        => string.Format(CultureInfo.CurrentCulture, Resources.PackMemberBackToFormat, version, instance);

    public string FormatPackMemberBackToChip(string version)
        => string.Format(CultureInfo.CurrentCulture, Resources.PackMemberBackToChipFormat, version);

    public string FormatPackMemberBackToConfirm(string name, string instance, string version)
        => string.Format(CultureInfo.CurrentCulture, Resources.PackMemberBackToConfirmFormat, name, instance, version);

    public string FormatPackMemberBackToUnpinConfirm(string name, string instance, string version)
        => string.Format(CultureInfo.CurrentCulture, Resources.PackMemberBackToUnpinConfirmFormat, name, instance, version);

    public string FormatPackMemberInUse(string version)
        => string.Format(CultureInfo.CurrentCulture, Resources.PackMemberInUseFormat, version);

    public string FormatPackMemberInUseDetached(string instance, string name, string version)
        => string.Format(CultureInfo.CurrentCulture, Resources.PackMemberInUseDetachedFormat, instance, name, version);

    /// <summary>"Main uses MeasureTools 1.1.10, detached from the modpack. "Back to 1.1.9" attaches it again."</summary>
    public string FormatPackMemberInUseDetachedBack(string instance, string name, string version, string pinned)
        => string.Format(CultureInfo.CurrentCulture, Resources.PackMemberInUseDetachedBackFormat, instance, name, version, pinned);

    /// <summary>"Main uses MeasureTools 1.1.10. The next pack update changes it back to 1.1.9."</summary>
    public string FormatPackMemberInUseNextUpdate(string instance, string name, string version, string pinned)
        => string.Format(CultureInfo.CurrentCulture, Resources.PackMemberInUseNextUpdateFormat, instance, name, version, pinned);

    public string FormatPackMemberInUsePlain(string instance, string name, string version)
        => string.Format(CultureInfo.CurrentCulture, Resources.PackMemberInUsePlainFormat, instance, name, version);

    public string PackCopyForumList => Resources.PackCopyForumList;

    public string PackMakeNextVersion => Resources.PackMakeNextVersion;

    public string PackForumListCopied => Resources.PackForumListCopied;

    public string PackForumListName => Resources.PackForumListName;

    public string PackDeprecated => Resources.PackDeprecated;

    public string PackStatusUnknown => Resources.PackStatusUnknown;

    public string PackCompatibilityUnknown => Resources.PackCompatibilityUnknown;

    public string PackResultInstalled => Resources.PackResultInstalled;

    public string PackResultReplaced => Resources.PackResultReplaced;

    public string PackResultAlreadyInstalled => Resources.PackResultAlreadyInstalled;

    public string PackResultUnresolved => Resources.PackResultUnresolved;

    public string PackResultFailed => Resources.PackResultFailed;

    public string PackResultNotAttempted => Resources.PackResultNotAttempted;

    public string PackResultSkipped => Resources.PackResultSkipped;

    public string PackInstanceChanged => Resources.PackInstanceChanged;

    public string PackNothingInstalled => Resources.PackNothingInstalled;

    public string ReleaseStable => Resources.ReleaseStable;

    public string ReleaseTesting => Resources.ReleaseTesting;

    public string ReleaseDev => Resources.ReleaseDev;

    public string ReleaseUnknown => Resources.ReleaseUnknown;

    public string ReleaseChannelStable => Resources.ReleaseChannelStable;

    public string ReleaseChannelTesting => Resources.ReleaseChannelTesting;

    public string ReleaseChannelDev => Resources.ReleaseChannelDev;

    public string SettingsGame => Resources.SettingsGame;

    public string SetupGameDirectory => Resources.SetupGameDirectory;

    public string SetupGameDirectoryHint => Resources.SetupGameDirectoryHint;

    public string SetupBannerNotSaved => Resources.SetupBannerNotSaved;

    public string SetupBannerFolderMissing => Resources.SetupBannerFolderMissing;

    public string SetupBannerNotGameFolder => Resources.SetupBannerNotGameFolder;

    public string SetupBannerAction => Resources.SetupBannerAction;

    public string SharedProfileCreateInstance => Resources.SharedProfileCreateInstance;

    public string SharedProfileDismiss => Resources.SharedProfileDismiss;

    public string SharedProfileModalTitle => Resources.SharedProfileModalTitle;

    public string SharedProfileModalCopies => Resources.SharedProfileModalCopies;

    public string SharedProfileModalUnchanged => Resources.SharedProfileModalUnchanged;

    public string SharedProfileModalSettings => Resources.SharedProfileModalSettings;

    public string SharedProfileImporting => Resources.SharedProfileImporting;

    public string SharedProfileInstanceName => Resources.SharedProfileInstanceName;

    public string SetupBrowse => Resources.SetupBrowse;

    public string SetupSave => Resources.SetupSave;

    public string SetupUseThisFolder => Resources.SetupUseThisFolder;

    public string SetupFoundGame => Resources.SetupFoundGame;

    public string SetupFoundGames => Resources.SetupFoundGames;

    public string FormatSetupFoundGame(string version, string directory)
        => string.Format(CultureInfo.CurrentCulture, Resources.SetupFoundGameFormat, version, directory);

    public string SetupUseFoundGame => Resources.SetupUseFoundGame;

    public string SetupUseSelectedGame => Resources.SetupUseSelectedGame;

    public string SetupLater => Resources.SetupLater;

    public string SetupLoader => Resources.SetupLoader;

    public string SetupLoaderDirectory => Resources.SetupLoaderDirectory;

    public string SetupLoaderDirectoryHint => Resources.SetupLoaderDirectoryHint;

    public string SetupInstallLoader => Resources.SetupInstallLoader;

    public string SetupUseExisting => Resources.SetupUseExisting;

    public string SetupFoundLoader => Resources.SetupFoundLoader;

    public string SetupSaved => Resources.SetupSaved;

    public string SetupDirectoryMissing => Resources.SetupDirectoryMissing;

    public string SetupNotGameFolder => Resources.SetupNotGameFolder;

    public string FormatSetupGameFolderBelow(string folder)
        => string.Format(CultureInfo.CurrentCulture, Resources.SetupGameFolderBelowFormat, folder);

    public string SetupNoLoaderSelected => Resources.SetupNoLoaderSelected;

    public string SettingsLoadersTitle => Resources.SettingsLoadersTitle;

    public string SettingsLoadersHint => Resources.SettingsLoadersHint;

    public string SettingsLoaderUnused => Resources.SettingsLoaderUnused;

    public string SettingsLoaderForget => Resources.SettingsLoaderForget;

    public string SettingsLoaderInstallAnother => Resources.SettingsLoaderInstallAnother;

    public string SettingsLoaderRemoveConfirm => Resources.SettingsLoaderRemoveConfirm;

    public string SetupLoaderInstalledUnknownVersion => Resources.SetupLoaderInstalledUnknownVersion;

    public string LaunchWithoutModLoader => Resources.LaunchWithoutModLoader;

    public string LaunchActiveInstance => Resources.LaunchActiveInstance;

    public string LaunchStaysOpenForWork => Resources.LaunchStaysOpenForWork;

    public string LaunchInstanceMissing => Resources.LaunchInstanceMissing;

    public string LaunchAlreadyRunning => Resources.LaunchAlreadyRunning;

    public string LaunchAlreadyRunningAfterCrash => Resources.LaunchAlreadyRunningAfterCrash;

    public string LaunchEndGame => Resources.LaunchEndGame;

    public string LaunchEndGameConfirm => Resources.LaunchEndGameConfirm;

    public string LaunchGameEnded => Resources.LaunchGameEnded;

    public string LaunchEndGameFailed => Resources.LaunchEndGameFailed;

    public string ModalGameSettingsLabel => Resources.ModalGameSettingsLabel;

    public string ModalGameSettingsHint => Resources.ModalGameSettingsHint;

    public string ModalGameSettingsNoGameFile => Resources.ModalGameSettingsNoGameFile;

    public string GameSettingsFromGame => Resources.GameSettingsFromGame;

    public string GameSettingsGameDefaults => Resources.GameSettingsGameDefaults;

    public string SelectAPreset => Resources.SelectAPreset;

    public string ModalSettingsPresetNoGameVersion => Resources.ModalSettingsPresetNoGameVersion;

    public string PresetModalTitle => Resources.PresetModalTitle;

    public string PresetModalHint => Resources.PresetModalHint;

    public string PresetModalNoSettings => Resources.PresetModalNoSettings;

    public string InstanceSaveSettingsPreset => Resources.InstanceSaveSettingsPreset;

    public string InstanceCopySettingsToGame => Resources.InstanceCopySettingsToGame;

    public string CopySettingsToGameTitle => Resources.CopySettingsToGameTitle;

    public string FormatCopySettingsToGameText(string instanceName, string backupFolder)
        => string.Format(CultureInfo.CurrentCulture, Resources.CopySettingsToGameTextFormat, instanceName, backupFolder);

    public string CopySettingsToGameConfirm => Resources.CopySettingsToGameConfirm;

    public string CopySettingsToGameNoSettings => Resources.CopySettingsToGameNoSettings;

    public string CopySettingsToGameGameRunning => Resources.CopySettingsToGameGameRunning;

    public string GameDataCopy => Resources.GameDataCopy;

    public string GameDataCopySource => Resources.GameDataCopySource;

    public string GameDataCopyFromGame => Resources.GameDataCopyFromGame;

    public string FormatCopySettingsTitle(string instanceName)
        => string.Format(CultureInfo.CurrentCulture, Resources.CopySettingsTitleFormat, instanceName);

    public string FormatCopySettingsText(string instanceName, string backupFolder)
        => string.Format(CultureInfo.CurrentCulture, Resources.CopySettingsTextFormat, instanceName, backupFolder);

    public string FormatCopySettingsFromPreset(string presetName)
        => string.Format(CultureInfo.CurrentCulture, Resources.CopySettingsFromPresetFormat, presetName);

    public string CopySettingsEmpty => Resources.CopySettingsEmpty;

    public string FormatSettingsCopied(string instanceName)
        => string.Format(CultureInfo.CurrentCulture, Resources.SettingsCopiedFormat, instanceName);

    public string ToastCopySettingsFailed => Resources.ToastCopySettingsFailed;

    public string FormatCopyHudLayoutsTitle(string instanceName)
        => string.Format(CultureInfo.CurrentCulture, Resources.CopyHudLayoutsTitleFormat, instanceName);

    public string CopyHudLayoutsEmpty => Resources.CopyHudLayoutsEmpty;

    public string FormatHudLayoutsCopied(string instanceName)
        => string.Format(CultureInfo.CurrentCulture, Resources.HudLayoutsCopiedFormat, instanceName);

    public string ToastCopyHudLayoutsFailed => Resources.ToastCopyHudLayoutsFailed;

    public string InstanceKeepGameBuild => Resources.InstanceKeepGameBuild;

    public string InstanceUseCurrentGameBuild => Resources.InstanceUseCurrentGameBuild;

    public string FormatInstanceGameBuild(string build)
        => string.Format(CultureInfo.CurrentCulture, Resources.InstanceGameBuildFormat, build);

    public string FormatInstanceGameBuildNotFound(string build)
        => string.Format(CultureInfo.CurrentCulture, Resources.InstanceGameBuildNotFoundFormat, build);

    public string FormatInstanceGameBuildToolTip(string build)
        => string.Format(CultureInfo.CurrentCulture, Resources.InstanceGameBuildToolTipFormat, build);

    public string SettingsGameBuildsTitle => Resources.SettingsGameBuildsTitle;

    public string SettingsGameBuildsHint => Resources.SettingsGameBuildsHint;

    public string FormatSettingsGameBuildUsedBy(string instanceNames)
        => string.Format(CultureInfo.CurrentCulture, Resources.SettingsGameBuildUsedByFormat, instanceNames);

    public string SettingsGameBuildUnused => Resources.SettingsGameBuildUnused;

    public string FormatSettingsGameBuildRemoveConfirm(string build, string size)
        => string.Format(CultureInfo.CurrentCulture, Resources.SettingsGameBuildRemoveConfirmFormat, build, size);

    public string FormatSettingsGameBuildRemoving(string build)
        => string.Format(CultureInfo.CurrentCulture, Resources.SettingsGameBuildRemovingFormat, build);

    public string FormatSettingsGameBuildRemoved(string build, string size)
        => string.Format(CultureInfo.CurrentCulture, Resources.SettingsGameBuildRemovedFormat, build, size);

    public string SettingsGameBuildInUse => Resources.SettingsGameBuildInUse;

    public string SettingsGameBuildInstanceUnreadable => Resources.SettingsGameBuildInstanceUnreadable;

    public string SettingsGameBuildIsGameFolder => Resources.SettingsGameBuildIsGameFolder;

    public string KeptGameBuildBusy => Resources.KeptGameBuildBusy;

    public string FormatKeptGameBuildInUseByProgram(string build)
        => string.Format(CultureInfo.CurrentCulture, Resources.KeptGameBuildInUseByProgramFormat, build);

    public string SetupAddGameBuild => Resources.SetupAddGameBuild;

    public string SetupAddGameBuildHint => Resources.SetupAddGameBuildHint;

    public string ModalGameBuildLabel => Resources.ModalGameBuildLabel;

    public string ModalGameBuildSettings => Resources.ModalGameBuildSettings;

    public string ModalGameBuildKept => Resources.ModalGameBuildKept;

    public string ModalGameBuildHint => Resources.ModalGameBuildHint;

    public string SettingsPresetsTitle => Resources.SettingsPresetsTitle;

    public string SettingsPresetsHint => Resources.SettingsPresetsHint;

    public string SettingsPresetsEmpty => Resources.SettingsPresetsEmpty;

    public string SettingsPresetsDeleteConfirm => Resources.SettingsPresetsDeleteConfirm;

    public string FormatToastPresetSaved(string name)
        => string.Format(CultureInfo.CurrentCulture, Resources.ToastPresetSavedFormat, name);

    public string FormatToastPresetNotApplied(string name)
        => string.Format(CultureInfo.CurrentCulture, Resources.ToastPresetNotAppliedFormat, name);

    public string FormatToastSettingsNotCopied(string name)
        => string.Format(CultureInfo.CurrentCulture, Resources.ToastSettingsNotCopiedFormat, name);

    public string FormatToastSettingsCopiedToGame(string name)
        => string.Format(CultureInfo.CurrentCulture, Resources.ToastSettingsCopiedToGameFormat, name);

    public string FormatToastSettingsBackup(string path)
        => string.Format(CultureInfo.CurrentCulture, Resources.ToastSettingsBackupFormat, path);

    public string FormatToastSettingsToGameFailed(string name)
        => string.Format(CultureInfo.CurrentCulture, Resources.ToastSettingsToGameFailedFormat, name);

    public string FormatLaunchLoaderNotInstalled(string loader)
        => string.Format(CultureInfo.CurrentCulture, Resources.LaunchLoaderNotInstalledFormat, loader);

    public string FormatLaunchNeededLoaderNotInstalled(string loader)
        => string.Format(CultureInfo.CurrentCulture, Resources.LaunchNeededLoaderNotInstalledFormat, loader);

    public string FormatLaunchInstallLoader(string loader)
        => string.Format(CultureInfo.CurrentCulture, Resources.LaunchInstallLoaderFormat, loader);

    public string FormatLaunchLoaderUpdate(string loader, string installed, string game, string offer)
        => string.Format(CultureInfo.CurrentCulture, Resources.LaunchLoaderUpdateFormat, loader, installed, game, offer);

    public string FormatLaunchLoaderInstallOlder(string loader, string installed, string game, string offer)
        => string.Format(CultureInfo.CurrentCulture, Resources.LaunchLoaderInstallOlderFormat, loader, installed, game, offer);

    public string FormatLaunchLoaderIncompatible(string loader, string installed, string game)
        => string.Format(CultureInfo.CurrentCulture, Resources.LaunchLoaderIncompatibleFormat, loader, installed, game);

    public string LaunchUpdateAndPlay => Resources.LaunchUpdateAndPlay;

    public string LaunchInstallAndPlay => Resources.LaunchInstallAndPlay;

    public string LaunchPlayAnyway => Resources.LaunchPlayAnyway;

    public string FormatLaunchPinnedLoaderNotInstallable(string loader, string version)
        => string.Format(CultureInfo.CurrentCulture, Resources.LaunchPinnedLoaderNotInstallableFormat, loader, version);

    public string LaunchUseAutomaticLoader => Resources.LaunchUseAutomaticLoader;

    public string FormatLaunchSetUpGameFirst(string loader)
        => string.Format(CultureInfo.CurrentCulture, Resources.LaunchSetUpGameFirstFormat, loader);

    public string FormatLaunchDifferentLoadersNeeded(string loaders)
        => string.Format(CultureInfo.CurrentCulture, Resources.LaunchDifferentLoadersNeededFormat, loaders);

    public string FormatLaunchLoaderNotListed(string loaders)
        => string.Format(CultureInfo.CurrentCulture, Resources.LaunchLoaderNotListedFormat, loaders);

    public string FormatLaunchListingsFailed(string reason)
        => string.Format(CultureInfo.CurrentCulture, Resources.LaunchListingsFailedFormat, reason);

    public string LaunchNoLoaderTakesInstance
        => string.Format(CultureInfo.CurrentCulture, Resources.LaunchNoLoaderTakesInstanceFormat, Resources.LaunchWithoutModLoader);

    public string LaunchWithoutModLoaderToolTip => Resources.LaunchWithoutModLoaderToolTip;

    public LocalizationService()
        : this(CultureInfo.CurrentUICulture)
    {
    }

    public LocalizationService(CultureInfo requestedCulture)
        : this(requestedCulture, TranslationFiles.None)
    {
    }

    /// <remarks>
    /// Resources has one manager for the whole process, so the newest service decides which translation
    /// files show, in the same way as it decides the culture.
    /// </remarks>
    public LocalizationService(CultureInfo requestedCulture, TranslationFiles translationFiles)
    {
        ArgumentNullException.ThrowIfNull(requestedCulture);
        TranslationFiles = translationFiles ?? throw new ArgumentNullException(nameof(translationFiles));
        _cultures =
        [
            .. BuiltCultures,
            .. translationFiles.Cultures
                .Where(culture => !BuiltCultures.Any(built => built.Name == culture.Name))
                .Select(culture => new SupportedCulture(culture.Name, PreviewDisplayName(culture))),
        ];
        TranslationResourceManager.Current.Files = translationFiles;
        TranslationResourceManager.Current.MarkUntranslatedTexts = false;
        SetCulture(ResolveSupportedCulture(requestedCulture));
    }

    public bool TrySetCulture(string? cultureName)
    {
        var supportedCulture = ResolveSupportedCulture(cultureName);
        SetCulture(supportedCulture);
        return supportedCulture is not null;
    }

    /// <summary>
    /// Shows the language the user chose earlier. When Borea does not have that language any more, for example
    /// because its translation file was removed, the language that the service started with stays.
    /// </summary>
    public void ApplySavedCulture(string? cultureName)
    {
        if (ResolveSupportedCulture(cultureName) is { } supportedCulture)
            SetCulture(supportedCulture);
    }

    public string FormatViewNotFound(string viewName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(viewName);
        return string.Format(CultureInfo.CurrentCulture, Resources.ViewNotFoundFormat, viewName);
    }

    public string FormatSetupLoaderInstalled(string loaderName, string version, string directory)
        => string.Format(CultureInfo.CurrentCulture, Resources.SetupLoaderInstalledFormat, loaderName, version, directory);

    public string FormatSettingsLoaderUsedBy(string instances)
        => string.Format(CultureInfo.CurrentCulture, Resources.SettingsLoaderUsedByFormat, instances);

    public string FormatSettingsLoaderRatedForGameFolder(string build)
        => string.Format(CultureInfo.CurrentCulture, Resources.SettingsLoaderRatedForGameFolderFormat, build);

    public string FormatSettingsLoaderRatedForKept(string build, string instance)
        => string.Format(CultureInfo.CurrentCulture, Resources.SettingsLoaderRatedForKeptFormat, build, instance);

    public string FormatSettingsLoaderInUse(string instances)
        => string.Format(CultureInfo.CurrentCulture, Resources.SettingsLoaderInUseFormat, instances);

    public string FormatSettingsLoaderYourFolder(string loader)
        => string.Format(CultureInfo.CurrentCulture, Resources.SettingsLoaderYourFolderFormat, loader);

    public string FormatSettingsLoaderRemoved(string loader, string version)
        => string.Format(CultureInfo.CurrentCulture, Resources.SettingsLoaderRemovedFormat, loader, version);

    public string FormatSetupUpdateLoader(string version)
        => string.Format(CultureInfo.CurrentCulture, Resources.SetupUpdateLoaderFormat, version);

    public string FormatContentDownloadsExact(string count)
        => string.Format(CultureInfo.CurrentCulture, Resources.ContentDownloadsExactFormat, count);

    public string FormatAboutFolderMissing(string folder)
        => string.Format(CultureInfo.CurrentCulture, Resources.AboutFolderMissingFormat, folder);

    public string FormatAboutCannotOpen(string target)
        => string.Format(CultureInfo.CurrentCulture, Resources.AboutCannotOpenFormat, target);

    public string FormatDiscoverInstalledIn(string instance)
        => string.Format(CultureInfo.CurrentCulture, Resources.DiscoverInstalledInFormat, instance);

    public string FormatDiscoverAddTo(string instance)
        => string.Format(CultureInfo.CurrentCulture, Resources.DiscoverAddToFormat, instance);

    public string FormatContentReplaceVersion(string installedVersion)
        => string.Format(CultureInfo.CurrentCulture, Resources.ContentReplaceVersionFormat, installedVersion);

    public string FormatContentReplaceVersionIn(string installedVersion, string instance)
        => string.Format(CultureInfo.CurrentCulture, Resources.ContentReplaceVersionInFormat, installedVersion, instance);

    public string FormatContentReplaceVersionAnyway(string installedVersion)
        => string.Format(CultureInfo.CurrentCulture, Resources.ContentReplaceVersionAnywayFormat, installedVersion);

    public string FormatDiscoverAddingTo(string instance)
        => string.Format(CultureInfo.CurrentCulture, Resources.DiscoverAddingToFormat, instance);

    /// <summary>The text before and after the instance name of <see cref="FormatDiscoverAddingTo"/>, so a page can style the name.</summary>
    public (string Before, string After) SplitDiscoverAddingTo() => SplitAroundValue(Resources.DiscoverAddingToFormat);

    public string FormatDiscoverKeptBuildUnavailable(string instance, string build)
        => string.Format(CultureInfo.CurrentCulture, Resources.DiscoverKeptBuildUnavailableFormat, instance, build);

    /// <summary>The text before and after the names of <see cref="FormatContentByAuthor"/>, so a row can show each name as a link.</summary>
    public (string Before, string After) SplitContentByAuthor() => SplitAroundValue(Resources.ContentByAuthorFormat);

    private static (string Before, string After) SplitAroundValue(string format)
    {
        var parts = format.Split("{0}");
        return parts.Length == 2 ? (parts[0], parts[1]) : (format, "");
    }

    public string FormatDiscoverInstalledMod(string name)
        => string.Format(CultureInfo.CurrentCulture, Resources.DiscoverInstalledModFormat, name);

    public string FormatDiscoverIndexStale(string age)
        => string.Format(CultureInfo.CurrentCulture, Resources.DiscoverIndexStaleFormat, age);

    public string FormatDiscoverModCount(int count)
        => FormatCount(count, Resources.DiscoverCountModOne, Resources.DiscoverCountModsFormat);

    public string FormatDiscoverLoaderCount(int count)
        => FormatCount(count, Resources.DiscoverCountLoaderOne, Resources.DiscoverCountLoadersFormat);

    public string FormatDiscoverPackCount(int count)
        => FormatCount(count, Resources.DiscoverCountPackOne, Resources.DiscoverCountPacksFormat);

    public string FormatDiscoverVehicleCount(int count)
        => FormatCount(count, Resources.DiscoverCountVehicleOne, Resources.DiscoverCountVehiclesFormat);

    public string FormatDiscoverSaveCount(int count)
        => FormatCount(count, Resources.DiscoverCountSaveOne, Resources.DiscoverCountSavesFormat);

    /// <summary>"5 of 12 mods", where <paramref name="total"/> is the count as the unfiltered list names it.</summary>
    public string FormatDiscoverCountShown(int shown, string total)
        => string.Format(CultureInfo.CurrentCulture, Resources.DiscoverCountShownFormat, shown, total);

    public string FormatListingDownloading(string size)
        => string.Format(CultureInfo.CurrentCulture, Resources.ListingDownloadingFormat, size);

    public string FormatListingReadFailed(string reason)
        => string.Format(CultureInfo.CurrentCulture, Resources.ListingReadFailedFormat, reason);

    public string FormatListingLoadFailed(string reason)
        => string.Format(CultureInfo.CurrentCulture, Resources.ListingLoadFailedFormat, reason);

    public string FormatListingArchiveRoot(string release, string folder)
        => string.Format(CultureInfo.CurrentCulture, Resources.ListingArchiveRootFormat, release, folder);

    public string FormatListingArchiveCodeMod(string assembly)
        => string.Format(CultureInfo.CurrentCulture, Resources.ListingArchiveCodeModFormat, assembly);

    public string FormatListingArchiveNoRoot(string release)
        => string.Format(CultureInfo.CurrentCulture, Resources.ListingArchiveNoRootFormat, release);

    public string FormatListingArchiveProblem(string reason)
        => string.Format(CultureInfo.CurrentCulture, Resources.ListingArchiveProblemFormat, reason);

    public string FormatListingArchiveNotChecked(string reason)
        => string.Format(CultureInfo.CurrentCulture, Resources.ListingArchiveNotCheckedFormat, reason.TrimEnd('.'));

    public string FormatListingDependencyPreserved(string ids)
        => string.Format(CultureInfo.CurrentCulture, Resources.ListingDependencyPreservedFormat, ids);

    public string FormatListingDependencyNotListed(string id)
        => string.Format(CultureInfo.CurrentCulture, Resources.ListingDependencyNotListedFormat, id);

    public string FormatListingDeclared(string release)
        => string.Format(CultureInfo.CurrentCulture, Resources.ListingDeclaredFormat, release);

    public string FormatListingDeclaredNone(string release)
        => string.Format(CultureInfo.CurrentCulture, Resources.ListingDeclaredNoneFormat, release);

    public string FormatListingDeclaredNoRoot(string release)
        => string.Format(CultureInfo.CurrentCulture, Resources.ListingDeclaredNoRootFormat, release);

    public string FormatListingDeclaredNoModToml(string release)
        => string.Format(CultureInfo.CurrentCulture, Resources.ListingDeclaredNoModTomlFormat, release);

    public string FormatListingLoaderSet(string id)
        => string.Format(CultureInfo.CurrentCulture, Resources.ListingLoaderSetFormat, id);

    public string FormatListingDeclaredRequired(string id)
        => string.Format(CultureInfo.CurrentCulture, Resources.ListingDeclaredRequiredFormat, id);

    public string FormatListingDeclaredOptional(string id)
        => string.Format(CultureInfo.CurrentCulture, Resources.ListingDeclaredOptionalFormat, id);

    public string FormatListingImageFacts(string width, string height, string size)
        => string.Format(CultureInfo.CurrentCulture, Resources.ListingImageFactsFormat, width, height, size);

    public string FormatListingImageChanged(string changes)
        => string.Format(CultureInfo.CurrentCulture, Resources.ListingImageChangedFormat, changes);

    public string FormatListingImageChangedPixels(string width, string height, string newWidth, string newHeight)
        => string.Format(CultureInfo.CurrentCulture, Resources.ListingImageChangedPixelsFormat, width, height, newWidth, newHeight);

    public string FormatListingImageChangedBytes(string size, string newSize)
        => string.Format(CultureInfo.CurrentCulture, Resources.ListingImageChangedBytesFormat, size, newSize);

    public string FormatListingImageCheckFailed(string problem)
        => string.Format(CultureInfo.CurrentCulture, Resources.ListingImageCheckFailedFormat, problem);

    public string FormatListingImageNoLongerFits(string problem)
        => string.Format(CultureInfo.CurrentCulture, Resources.ListingImageNoLongerFitsFormat, problem);

    public string FormatListingImageBranch(string branch)
        => string.Format(CultureInfo.CurrentCulture, Resources.ListingImageBranchFormat, branch);

    public string FormatListingImageCommitAddress(string url)
        => string.Format(CultureInfo.CurrentCulture, Resources.ListingImageCommitAddressFormat, url);

    public string FormatListingSpaceDockNotNumber(string value)
        => string.Format(CultureInfo.CurrentCulture, Resources.ListingSpaceDockNotNumberFormat, value);

    public string FormatListingReleasesShareHost(string host, string id)
        => string.Format(CultureInfo.CurrentCulture, Resources.ListingReleasesShareHostFormat, host, id);

    public string FormatListingGameMinProposal(string gameMin)
        => string.Format(CultureInfo.CurrentCulture, Resources.ListingGameMinProposalFormat, gameMin);

    /// <summary>
    /// The mark of a release that needs mods that are not listed, such as "needs 'A' and one of 'B', 'C'".
    /// Each entry holds the ids of which one is enough.
    /// </summary>
    public string FormatListingMemberCannotBePinned(IReadOnlyList<IReadOnlyList<string>> needs)
        => string.Format(CultureInfo.CurrentCulture, Resources.ListingMemberCannotBePinnedFormat, string.Join(Resources.ListingMemberNeedsAnd, needs.Select(ids =>
        {
            var quoted = string.Join(", ", ids.Select(id => $"'{id}'"));
            return ids.Count == 1 ? quoted : string.Format(CultureInfo.CurrentCulture, Resources.ListingMemberNeedsOneOfFormat, quoted);
        })));

    public string FormatListingMemberDisputed(string id, string? reason)
    {
        var text = string.Format(CultureInfo.CurrentCulture, Resources.ListingMemberDisputedFormat, id);
        return string.IsNullOrWhiteSpace(reason) ? text : $"{text} {reason}";
    }

    public string FormatListingMissingChoose(string need)
        => string.Format(CultureInfo.CurrentCulture, Resources.ListingMissingChooseFormat, need);

    public string FormatListingMissingNotListed(string need)
        => string.Format(CultureInfo.CurrentCulture, Resources.ListingMissingNotListedFormat, need);

    public string FormatListingMissingNoRelease(string need)
        => string.Format(CultureInfo.CurrentCulture, Resources.ListingMissingNoReleaseFormat, need);

    public string FormatListingMemberGone(string id, string version, string date)
        => string.Format(CultureInfo.CurrentCulture, Resources.ListingMemberGoneFormat, id, version, date);

    public string FormatListingMemberNamedInRetraction(string version, string id, string reason)
        => string.Format(CultureInfo.CurrentCulture, Resources.ListingMemberNamedInRetractionFormat, version, id, reason);

    public string FormatListingMemberUseNewer(string version)
        => string.Format(CultureInfo.CurrentCulture, Resources.ListingMemberUseNewerFormat, version);

    public string FormatListingLeftOut(string instanceName)
        => string.Format(CultureInfo.CurrentCulture, Resources.ListingLeftOutFormat, instanceName);

    public string FormatListingLeftOutNotInstalledByBorea(string id)
        => string.Format(CultureInfo.CurrentCulture, Resources.ListingLeftOutNotInstalledByBoreaFormat, id);

    public string FormatListingLeftOutModLoader(string id, string version)
        => string.Format(CultureInfo.CurrentCulture, Resources.ListingLeftOutModLoaderFormat, id, version);

    public string FormatListingLeftOutModLoaderUnknownVersion(string id)
        => string.Format(CultureInfo.CurrentCulture, Resources.ListingLeftOutModLoaderUnknownVersionFormat, id);

    public string FormatListingLeftOutDisabled(string id, string version)
        => string.Format(CultureInfo.CurrentCulture, Resources.ListingLeftOutDisabledFormat, id, version);

    public string FormatListingLeftOutNotListed(string id, string version)
        => string.Format(CultureInfo.CurrentCulture, Resources.ListingLeftOutNotListedFormat, id, version);

    public string FormatListingLeftOutYanked(string id, string version)
        => string.Format(CultureInfo.CurrentCulture, Resources.ListingLeftOutYankedFormat, id, version);

    public string FormatListingLeftOutDownloadGone(string id, string version, string date)
        => string.Format(CultureInfo.CurrentCulture, Resources.ListingLeftOutDownloadGoneFormat, id, version, date);

    public string FormatListingLeftOutReleaseNotListed(string id, string version)
        => string.Format(CultureInfo.CurrentCulture, Resources.ListingLeftOutReleaseNotListedFormat, id, version);

    public string FormatListingLeftOutChanged(string id, string version)
        => string.Format(CultureInfo.CurrentCulture, Resources.ListingLeftOutChangedFormat, id, version);

    public string FormatListingNextVersion(string id, string version)
        => string.Format(CultureInfo.CurrentCulture, Resources.ListingNextVersionFormat, id, version);

    public string FormatListingPackNotListed(string id)
        => string.Format(CultureInfo.CurrentCulture, Resources.ListingPackNotListedFormat, id);

    public string FormatListingPackVersionTaken(string taken, string version)
        => string.Format(CultureInfo.CurrentCulture, Resources.ListingPackVersionTakenFormat, taken, version);

    public string FormatListingPackNoFreeVersion(string version)
        => string.Format(CultureInfo.CurrentCulture, Resources.ListingPackNoFreeVersionFormat, version);

    public string FormatListingPackCheckFailed(string version, string reason)
        => string.Format(CultureInfo.CurrentCulture, Resources.ListingPackCheckFailedFormat, version, reason);

    public string FormatListingPackVersionNotHigher(string version, string highest)
        => string.Format(CultureInfo.CurrentCulture, Resources.ListingPackVersionNotHigherFormat, version, highest);

    public string FormatListingPackReleasedAtNotLater(string releasedAt, string newest, string version)
        => string.Format(CultureInfo.CurrentCulture, Resources.ListingPackReleasedAtNotLaterFormat, releasedAt, newest, version);

    public string FormatListingPackRetracted(string version, string? reason) => reason is null
        ? string.Format(CultureInfo.CurrentCulture, Resources.ListingPackRetractedNoReasonFormat, version)
        : string.Format(CultureInfo.CurrentCulture, Resources.ListingPackRetractedFormat, version, reason);

    public string FormatListingPackPullRequestText(string path)
        => string.Format(CultureInfo.CurrentCulture, Resources.ListingPackPullRequestTextFormat, path);

    public string FormatListingNewPackPullRequestText(string path, string ownerPath)
        => string.Format(CultureInfo.CurrentCulture, Resources.ListingNewPackPullRequestTextFormat, path, ownerPath);

    public string FormatListingOwnerFileText(string ownerPath)
        => string.Format(CultureInfo.CurrentCulture, Resources.ListingOwnerFileTextFormat, ownerPath);

    public string FormatListingSaved(string fileName)
        => string.Format(CultureInfo.CurrentCulture, Resources.ListingSavedFormat, fileName);

    public string FormatListingShareArchiveSaved(string fileName, string sha256, string sizeText)
        => string.Format(CultureInfo.CurrentCulture, Resources.ListingShareArchiveSavedFormat, fileName, sha256, sizeText);

    public string FormatListingShareHostSigningIn(string host)
        => string.Format(CultureInfo.CurrentCulture, Resources.ListingShareHostSigningInFormat, host);

    public string FormatListingShareHostUploading(string host)
        => string.Format(CultureInfo.CurrentCulture, Resources.ListingShareHostUploadingFormat, host);

    public string FormatListingShareHostChecksFailed(string host)
        => string.Format(CultureInfo.CurrentCulture, Resources.ListingShareHostChecksFailedFormat, host);

    public string FormatListingShareHostOpenFailed(string reason)
        => string.Format(CultureInfo.CurrentCulture, Resources.ListingShareHostOpenFailedFormat, reason);

    public string FormatShareSummaryMods(string mods)
        => string.Format(CultureInfo.CurrentCulture, Resources.ShareSummaryModsFormat, mods);

    public string FormatSharePicturesHint(int count, string size)
        => string.Format(CultureInfo.CurrentCulture, Resources.SharePicturesHintFormat, count, size);

    public string FormatSharePicturesNewVersionHint(int count, string size)
        => string.Format(CultureInfo.CurrentCulture, Resources.SharePicturesNewVersionHintFormat, count, size);

    public string FormatSharePictureTooLarge(string name, string size)
        => string.Format(CultureInfo.CurrentCulture, Resources.SharePictureTooLargeFormat, name, size);

    public string FormatSharePictureNotImage(string name)
        => string.Format(CultureInfo.CurrentCulture, Resources.SharePictureNotImageFormat, name);

    public string FormatSharePictureAnimated(string name)
        => string.Format(CultureInfo.CurrentCulture, Resources.SharePictureAnimatedFormat, name);

    public string FormatShareSummaryPictures(int count)
        => string.Format(CultureInfo.CurrentCulture, Resources.ShareSummaryPicturesFormat, count);

    public string FormatSharePicturesSending(int position, int count)
        => string.Format(CultureInfo.CurrentCulture, Resources.SharePicturesSendingFormat, position, count);

    public string FormatSharePicturesMissing(int missing, int count)
        => string.Format(CultureInfo.CurrentCulture, Resources.SharePicturesMissingFormat, missing, count);

    public string FormatSharePictureLostAnswer(string host)
        => string.Format(CultureInfo.CurrentCulture, Resources.SharePictureLostAnswerFormat, host);

    public string FormatSharePictureNotOwner(string host, string name)
        => string.Format(CultureInfo.CurrentCulture, Resources.SharePictureNotOwnerFormat, host, name);

    public string FormatSharePicturesNotOffered(string host)
        => string.Format(CultureInfo.CurrentCulture, Resources.SharePicturesNotOfferedFormat, host);

    public string FormatSharePictureTooLargeOnHost(string host)
        => string.Format(CultureInfo.CurrentCulture, Resources.SharePictureTooLargeOnHostFormat, host);

    public string FormatShareNeedsBuild(string build)
        => string.Format(CultureInfo.CurrentCulture, Resources.ShareNeedsBuildFormat, build);

    public string FormatShareHostOne(string host)
        => string.Format(CultureInfo.CurrentCulture, Resources.ShareHostOneFormat, host);

    public string FormatShareHostLimitVehicle(string size)
        => string.Format(CultureInfo.CurrentCulture, Resources.ShareHostLimitVehicleFormat, size);

    public string FormatShareHostLimitSave(string size)
        => string.Format(CultureInfo.CurrentCulture, Resources.ShareHostLimitSaveFormat, size);

    public string FormatShareHostRules(string host)
        => string.Format(CultureInfo.CurrentCulture, Resources.ShareHostRulesFormat, host);

    public string FormatShareCheckOnHost(string host)
        => string.Format(CultureInfo.CurrentCulture, Resources.ShareCheckOnHostFormat, host);

    public string FormatShareCheckHint(string host)
        => string.Format(CultureInfo.CurrentCulture, Resources.ShareCheckHintFormat, host);

    public string FormatShareSignIn(string host)
        => string.Format(CultureInfo.CurrentCulture, Resources.ShareSignInFormat, host);

    public string FormatShareCodeWarning(string host)
        => string.Format(CultureInfo.CurrentCulture, Resources.ShareCodeWarningFormat, host);

    public string FormatShareChecksPassed(int count, string host)
        => string.Format(CultureInfo.CurrentCulture, Resources.ShareChecksPassedFormat, count, host);

    public string FormatShareCheckDetail(string check, string message)
        => string.Format(CultureInfo.CurrentCulture, Resources.ShareCheckDetailFormat, check, message);

    public string FormatShareDetailsListing(string host)
        => string.Format(CultureInfo.CurrentCulture, Resources.ShareDetailsListingFormat, host);

    public string FormatShareVersionLine(string version)
        => string.Format(CultureInfo.CurrentCulture, Resources.ShareVersionLineFormat, version);

    public string FormatSharePublicNotice(string host)
        => string.Format(CultureInfo.CurrentCulture, Resources.SharePublicNoticeFormat, host);

    public string FormatSharePublishVersion(string version)
        => string.Format(CultureInfo.CurrentCulture, Resources.SharePublishVersionFormat, version);

    public string FormatListingShareHostCode(string page)
        => string.Format(CultureInfo.CurrentCulture, Resources.ListingShareHostCodeFormat, page);

    public string FormatListingShareHostTooLarge(string size, string host, string max)
        => string.Format(CultureInfo.CurrentCulture, Resources.ListingShareHostTooLargeFormat, size, host, max);

    public string FormatListingShareCheckPassed(string check)
        => string.Format(CultureInfo.CurrentCulture, Resources.ListingShareCheckPassedFormat, check);

    public string FormatListingShareCheckFailed(string check, string message)
        => string.Format(CultureInfo.CurrentCulture, Resources.ListingShareCheckFailedFormat, check, message);

    public string FormatListingShareHostUnexpected(string host)
        => string.Format(CultureInfo.CurrentCulture, Resources.ListingShareHostUnexpectedFormat, host);

    public string FormatListingShareHostSignedOut(string host)
        => string.Format(CultureInfo.CurrentCulture, Resources.ListingShareHostSignedOutFormat, host);

    public string FormatListingShareHostSignInRefused(string host)
        => string.Format(CultureInfo.CurrentCulture, Resources.ListingShareHostSignInRefusedFormat, host);

    public string FormatListingShareHostNetwork(string host)
        => string.Format(CultureInfo.CurrentCulture, Resources.ListingShareHostNetworkFormat, host);

    public string FormatShareOpenHost(string host)
        => string.Format(CultureInfo.CurrentCulture, Resources.ShareOpenHostFormat, host);

    public string FormatShareManageOnHost(string host)
        => string.Format(CultureInfo.CurrentCulture, Resources.ShareManageOnHostFormat, host);

    public string FormatShareManageMaybeYoursHint(string host)
        => string.Format(CultureInfo.CurrentCulture, Resources.ShareManageMaybeYoursHintFormat, host);

    public string FormatShareNewVersionChooseVehicle(string listing)
        => string.Format(CultureInfo.CurrentCulture, Resources.ShareNewVersionChooseVehicleFormat, listing);

    public string FormatShareNewVersionChooseSave(string listing)
        => string.Format(CultureInfo.CurrentCulture, Resources.ShareNewVersionChooseSaveFormat, listing);

    public string FormatShareErrorIdTakenIsMine(string id)
        => string.Format(CultureInfo.CurrentCulture, Resources.ShareErrorIdTakenIsMineFormat, id);

    public string FormatShareManageChangeTitle(string name)
        => string.Format(CultureInfo.CurrentCulture, Resources.ShareManageChangeTitleFormat, name);

    public string FormatShareManageSending(string host)
        => string.Format(CultureInfo.CurrentCulture, Resources.ShareManageSendingFormat, host);

    public string FormatShareManageSent(string host)
        => string.Format(CultureInfo.CurrentCulture, Resources.ShareManageSentFormat, host);

    public string FormatShareManageSentLater(string host)
        => string.Format(CultureInfo.CurrentCulture, Resources.ShareManageSentLaterFormat, host);

    public string FormatShareManageNotOffered(string host)
        => string.Format(CultureInfo.CurrentCulture, Resources.ShareManageNotOfferedFormat, host);

    public string FormatShareTakeDownTitle(string name)
        => string.Format(CultureInfo.CurrentCulture, Resources.ShareTakeDownTitleFormat, name);

    public string FormatShareTakeDownWarning(string version, string name, string host)
        => string.Format(CultureInfo.CurrentCulture, Resources.ShareTakeDownWarningFormat, version, name, host);

    public string FormatShareTakeDownVersion(string version)
        => string.Format(CultureInfo.CurrentCulture, Resources.ShareTakeDownVersionFormat, version);

    public string FormatShareTakingDown(string version)
        => string.Format(CultureInfo.CurrentCulture, Resources.ShareTakingDownFormat, version);

    public string FormatShareTakenDown(string version)
        => string.Format(CultureInfo.CurrentCulture, Resources.ShareTakenDownFormat, version);

    public string FormatShareTakenDownHeading(string name, string version)
        => string.Format(CultureInfo.CurrentCulture, Resources.ShareTakenDownHeadingFormat, name, version);

    public string FormatShareTakeDownLostAnswer(string host, string version)
        => string.Format(CultureInfo.CurrentCulture, Resources.ShareTakeDownLostAnswerFormat, host, version);

    public string FormatShareDoneHeading(string name)
        => string.Format(CultureInfo.CurrentCulture, Resources.ShareDoneHeadingFormat, name);

    public string FormatShareDoneNewListingLater(string host)
        => string.Format(CultureInfo.CurrentCulture, Resources.ShareDoneNewListingLaterFormat, host);

    public string FormatShareSignedIn(string host)
        => string.Format(CultureInfo.CurrentCulture, Resources.ShareSignedInFormat, host);

    public string FormatShareSignOut(string host)
        => string.Format(CultureInfo.CurrentCulture, Resources.ShareSignOutFormat, host);

    public string FormatShareErrorIdTaken(string id, string host)
        => string.Format(CultureInfo.CurrentCulture, Resources.ShareErrorIdTakenFormat, id, host);

    public string FormatShareErrorVersionTaken(string name, string version, string example)
        => string.Format(CultureInfo.CurrentCulture, Resources.ShareErrorVersionTakenFormat, name, version, example);

    public string FormatShareErrorNotOwner(string host, string name)
        => string.Format(CultureInfo.CurrentCulture, Resources.ShareErrorNotOwnerFormat, host, name);

    public string FormatShareErrorRateLimited(string host, string duration)
        => string.Format(CultureInfo.CurrentCulture, Resources.ShareErrorRateLimitedFormat, host, duration);

    public string FormatShareErrorRateLimitedLater(string host)
        => string.Format(CultureInfo.CurrentCulture, Resources.ShareErrorRateLimitedLaterFormat, host);

    public string FormatShareErrorUploadGone(string host)
        => string.Format(CultureInfo.CurrentCulture, Resources.ShareErrorUploadGoneFormat, host);

    public string FormatShareErrorTooLarge(string host)
        => string.Format(CultureInfo.CurrentCulture, Resources.ShareErrorTooLargeFormat, host);

    public string FormatShareErrorNoVehicles(string host)
        => string.Format(CultureInfo.CurrentCulture, Resources.ShareErrorNoVehiclesFormat, host);

    public string FormatShareErrorNoSaves(string host)
        => string.Format(CultureInfo.CurrentCulture, Resources.ShareErrorNoSavesFormat, host);

    public string FormatShareErrorUnavailable(string host)
        => string.Format(CultureInfo.CurrentCulture, Resources.ShareErrorUnavailableFormat, host);

    public string FormatShareErrorLostAnswer(string host)
        => string.Format(CultureInfo.CurrentCulture, Resources.ShareErrorLostAnswerFormat, host);

    public string FormatSharePickFrom(string name)
        => string.Format(CultureInfo.CurrentCulture, Resources.SharePickFromFormat, name);

    public string FormatShareUnchangedCopy(string name)
        => string.Format(CultureInfo.CurrentCulture, Resources.ShareUnchangedCopyFormat, name);

    public string FormatShareChangedVehicle(string name)
        => string.Format(CultureInfo.CurrentCulture, Resources.ShareChangedVehicleFormat, name);

    public string FormatShareChangedSave(string name)
        => string.Format(CultureInfo.CurrentCulture, Resources.ShareChangedSaveFormat, name);

    public string FormatShareErrorFile(string name)
        => string.Format(CultureInfo.CurrentCulture, Resources.ShareErrorFileFormat, name);

    public string FormatListingShareHostSaid(string host, string message)
        => string.Format(CultureInfo.CurrentCulture, Resources.ListingShareHostSaidFormat, host, message);

    public string FormatListingShareContentId(string kind, string id)
        => string.Format(CultureInfo.CurrentCulture, Resources.ListingShareContentIdFormat, kind, id);

    public string FormatListingShareNotProvided(string id)
        => string.Format(CultureInfo.CurrentCulture, Resources.ListingShareNotProvidedFormat, id);

    public string FormatListingShareDisabledProvider(string mod, string ids)
        => string.Format(CultureInfo.CurrentCulture, Resources.ListingShareDisabledProviderFormat, mod, ids);

    public string FormatListingShareInvalidFolder(string folder, string ids)
        => string.Format(CultureInfo.CurrentCulture, Resources.ListingShareInvalidFolderFormat, folder, ids);

    public string FormatListingShareSharedId(string id, string mods)
        => string.Format(CultureInfo.CurrentCulture, Resources.ListingShareSharedIdFormat, id, mods);

    public string FormatListingShareUnreadableFile(string path)
        => string.Format(CultureInfo.CurrentCulture, Resources.ListingShareUnreadableFileFormat, path);

    public string FormatListingOpenFailed(string reason)
        => string.Format(CultureInfo.CurrentCulture, Resources.ListingOpenFailedFormat, reason);

    public string FormatListingOpenedAddOwner(string ownerPath)
        => string.Format(CultureInfo.CurrentCulture, Resources.ListingOpenedAddOwnerFormat, ownerPath);

    public string FormatListingPublishText(string login)
        => string.Format(CultureInfo.CurrentCulture, Resources.ListingPublishTextFormat, login);

    public string FormatListingProofOwner(string repository)
        => string.Format(CultureInfo.CurrentCulture, Resources.ListingProofOwnerFormat, repository);

    public string FormatListingProofTopic(string repository, string topic)
        => string.Format(CultureInfo.CurrentCulture, Resources.ListingProofTopicFormat, repository, topic);

    public string FormatListingProofMarker(string repository)
        => string.Format(CultureInfo.CurrentCulture, Resources.ListingProofMarkerFormat, repository);

    public string FormatListingProofSpaceDockLink(string mod, string repository)
        => string.Format(CultureInfo.CurrentCulture, Resources.ListingProofSpaceDockLinkFormat, mod, repository);

    public string FormatListingProofPackOwner(string ownerPath)
        => string.Format(CultureInfo.CurrentCulture, Resources.ListingProofPackOwnerFormat, ownerPath);

    public string FormatListingFixTopic(string repository, string topic)
        => string.Format(CultureInfo.CurrentCulture, Resources.ListingFixTopicFormat, repository, topic);

    public string FormatListingFixMissing(string repository)
        => string.Format(CultureInfo.CurrentCulture, Resources.ListingFixMissingFormat, repository);

    public string FormatListingFixFork(string repository, string topic)
        => string.Format(CultureInfo.CurrentCulture, Resources.ListingFixForkFormat, repository, topic);

    public string FormatListingFixRenamed(string repository, string newName)
        => string.Format(CultureInfo.CurrentCulture, Resources.ListingFixRenamedFormat, repository, newName);

    public string FormatListingFixSpaceDockMod(string modId)
        => string.Format(CultureInfo.CurrentCulture, Resources.ListingFixSpaceDockModFormat, modId);

    public string FormatListingFixSpaceDockLink(string modId)
        => string.Format(CultureInfo.CurrentCulture, Resources.ListingFixSpaceDockLinkFormat, modId);

    public string FormatListingFixOtherFiles(string number)
        => string.Format(CultureInfo.CurrentCulture, Resources.ListingFixOtherFilesFormat, number);

    public string FormatListingFirstClaimDetail(string ownerPath)
        => string.Format(CultureInfo.CurrentCulture, Resources.ListingFirstClaimDetailFormat, ownerPath);

    public string FormatListingFixPackOwnedByOther(string ownerPath, string login)
        => string.Format(CultureInfo.CurrentCulture, Resources.ListingFixPackOwnedByOtherFormat, ownerPath, login);

    public string FormatListingFixPackIdTaken(string id)
        => string.Format(CultureInfo.CurrentCulture, Resources.ListingFixPackIdTakenFormat, id);

    public string FormatListingAppNotOnFork(string repository)
        => string.Format(CultureInfo.CurrentCulture, Resources.ListingAppNotOnForkFormat, repository);

    public string FormatListingForkNeedsSync(string repository)
        => string.Format(CultureInfo.CurrentCulture, Resources.ListingForkNeedsSyncFormat, repository);

    public string FormatListingOpened(string number)
        => string.Format(CultureInfo.CurrentCulture, Resources.ListingOpenedFormat, number);

    public string FormatListingUpdated(string number)
        => string.Format(CultureInfo.CurrentCulture, Resources.ListingUpdatedFormat, number);

    public string FormatListingUnchanged(string number)
        => string.Format(CultureInfo.CurrentCulture, Resources.ListingUnchangedFormat, number);

    public string FormatListingErrorRateLimit(string time)
        => string.Format(CultureInfo.CurrentCulture, Resources.ListingErrorRateLimitFormat, time);

    public string FormatListingErrorNotFound(string what)
        => string.Format(CultureInfo.CurrentCulture, Resources.ListingErrorNotFoundFormat, what);

    public string FormatListingErrorRefused(string what, string detail)
        => string.Format(CultureInfo.CurrentCulture, Resources.ListingErrorRefusedFormat, what, detail);

    public string FormatListingErrorForbidden(string what)
        => string.Format(CultureInfo.CurrentCulture, Resources.ListingErrorForbiddenFormat, what);

    public string FormatListingErrorPullRequestNotOnFork(string number)
        => string.Format(CultureInfo.CurrentCulture, Resources.ListingErrorPullRequestNotOnForkFormat, number);

    public string FormatListingErrorUnexpected(string what)
        => string.Format(CultureInfo.CurrentCulture, Resources.ListingErrorUnexpectedFormat, what);

    public string FormatListingPullRequest(string number)
        => string.Format(CultureInfo.CurrentCulture, Resources.ListingPullRequestFormat, number);

    public string FormatIndexUnreachable(string reason)
        => string.Format(CultureInfo.CurrentCulture, Resources.IndexUnreachableFormat, reason);

    public string FormatAboutIndexUpdated(string age)
        => string.Format(CultureInfo.CurrentCulture, Resources.AboutIndexUpdatedFormat, age);

    /// <summary>"just now", "5 minutes ago", "2 days ago", "3 months ago", "2 years ago", with the count rounded down.</summary>
    public string FormatTimeAgo(TimeSpan age)
    {
        if (age.TotalMinutes < 1)
            return Resources.TimeJustNow;
        if (age.TotalHours < 1)
            return FormatCount((int)age.TotalMinutes, Resources.TimeMinuteAgo, Resources.TimeMinutesAgoFormat);
        if (age.TotalDays < 1)
            return FormatCount((int)age.TotalHours, Resources.TimeHourAgo, Resources.TimeHoursAgoFormat);
        if (age.TotalDays < DaysPerMonth)
            return FormatCount((int)age.TotalDays, Resources.TimeDayAgo, Resources.TimeDaysAgoFormat);
        if (age.TotalDays < DaysPerYear)
            return FormatCount((int)(age.TotalDays / DaysPerMonth), Resources.TimeMonthAgo, Resources.TimeMonthsAgoFormat);

        return FormatCount((int)(age.TotalDays / DaysPerYear), Resources.TimeYearAgo, Resources.TimeYearsAgoFormat);
    }

    /// <summary>"just now", "5m ago", "2d ago", "2w ago", "3mo ago", "2y ago", with the count rounded down.</summary>
    public string FormatTimeAgoShort(TimeSpan age)
    {
        if (age.TotalMinutes < 1)
            return Resources.TimeJustNow;
        if (age.TotalHours < 1)
            return FormatShortAge((int)age.TotalMinutes, Resources.TimeMinutesAgoShortFormat);
        if (age.TotalDays < 1)
            return FormatShortAge((int)age.TotalHours, Resources.TimeHoursAgoShortFormat);
        if (age.TotalDays < DaysPerWeek)
            return FormatShortAge((int)age.TotalDays, Resources.TimeDaysAgoShortFormat);
        if (age.TotalDays < DaysPerMonth)
            return FormatShortAge((int)(age.TotalDays / DaysPerWeek), Resources.TimeWeeksAgoShortFormat);
        if (age.TotalDays < DaysPerYear)
            return FormatShortAge((int)(age.TotalDays / DaysPerMonth), Resources.TimeMonthsAgoShortFormat);

        return FormatShortAge((int)(age.TotalDays / DaysPerYear), Resources.TimeYearsAgoShortFormat);
    }

    // a month is a twelfth of a year, so an age just short of a year never reads as twelve months
    private const double DaysPerYear = 365.25;

    private const double DaysPerMonth = DaysPerYear / 12;

    private const double DaysPerWeek = 7;

    // the resx stays ASCII, so the toasts of the game builds put the no-break space in here
    private static string JoinKsaAndBuild(string format) => format.Replace("KSA {", "KSA" + NoBreakSpace + "{", StringComparison.Ordinal);

    private static string FormatCount(int count, string one, string format)
        => count == 1 ? one : string.Format(CultureInfo.CurrentCulture, format, count);

    private static string FormatShortAge(int count, string format)
        => string.Format(CultureInfo.CurrentCulture, format, count);

    public string FormatSharedProfileModCount(int count)
        => FormatCount(count, Resources.SharedProfileBannerOne, Resources.SharedProfileBannerFormat);

    public string FormatSharedProfileImportDisabled(IEnumerable<string> folderNames)
        => string.Format(CultureInfo.CurrentCulture, Resources.SharedProfileImportDisabledFormat, string.Join(", ", folderNames));

    public string FormatSharedProfileImportNotChecked(IEnumerable<string> folderNames)
        => string.Format(CultureInfo.CurrentCulture, Resources.SharedProfileImportNotCheckedFormat, string.Join(", ", folderNames));

    public string FormatModListCopyName(string instanceName)
        => string.Format(CultureInfo.CurrentCulture, Resources.ModListCopyNameFormat, instanceName);

    public string FormatModListInstallCount(int count)
        => string.Format(CultureInfo.CurrentCulture, Resources.ModListInstallCountFormat, count);

    public string FormatModListNotCopied(IReadOnlyCollection<string> folderNames)
        => folderNames.Count switch
        {
            0 => string.Empty,
            1 => string.Format(CultureInfo.CurrentCulture, Resources.ModListNotCopiedFormat, folderNames.First()),
            _ => string.Format(CultureInfo.CurrentCulture, Resources.ModListNotCopiedManyFormat, string.Join(", ", folderNames)),
        };

    public string FormatModListUnknown(string modId, string version)
        => string.Format(CultureInfo.CurrentCulture, Resources.ModListUnknownFormat, modId, version);

    public string FormatModListUnreadable(string fileName, string reason)
        => string.Format(CultureInfo.CurrentCulture, Resources.ModListUnreadableFormat, fileName, reason);

    public string FormatModListNewerFormat(string fileName, int format)
        => string.Format(CultureInfo.CurrentCulture, Resources.ModListNewerFormatFormat, fileName, format);

    public string FormatModListExported(string instanceName, string fileName)
        => string.Format(CultureInfo.CurrentCulture, Resources.ModListExportedFormat, instanceName, fileName);

    public string FormatModListCopied(string instanceName)
        => string.Format(CultureInfo.CurrentCulture, Resources.ModListCopiedFormat, instanceName);

    public string FormatModListNotExported(string folders)
        => string.Format(CultureInfo.CurrentCulture, Resources.ModListNotExportedFormat, folders);

    public string FormatPackModCount(int count)
        => string.Format(CultureInfo.CurrentCulture, Resources.PackModCountFormat, count);

    public string FormatPackReleasedOn(string date)
        => string.Format(CultureInfo.CurrentCulture, Resources.PackReleasedOnFormat, date);

    public string FormatPackNewerReleases(int newer, int total)
        => newer == 1
            ? string.Format(CultureInfo.CurrentCulture, Resources.PackNewerReleasesOneFormat, total)
            : string.Format(CultureInfo.CurrentCulture, Resources.PackNewerReleasesFormat, newer, total);

    /// <summary>The count of a pack that pins vehicles or saves besides its mods.</summary>
    public string FormatPackNewerItems(int newer, int total)
        => newer == 1
            ? string.Format(CultureInfo.CurrentCulture, Resources.PackNewerItemsOneFormat, total)
            : string.Format(CultureInfo.CurrentCulture, Resources.PackNewerItemsFormat, newer, total);

    /// <param name="kindFolder">The shown name of the folder of all vehicles or all saves.</param>
    public string FormatPackContentNameTaken(string name, string folder, string kindFolder)
        => string.Format(CultureInfo.CurrentCulture, Resources.PackContentNameTakenFormat, name, folder, kindFolder);

    public string FormatContentNameTaken(string folder, string kindFolder)
        => string.Format(CultureInfo.CurrentCulture, Resources.ContentNameTakenFormat, folder, kindFolder);

    public string FormatPackContentNameTakenShort(string folder)
        => string.Format(CultureInfo.CurrentCulture, Resources.PackContentNameTakenShortFormat, folder);

    public string PackContentChangedShort => Resources.PackContentChangedShort;

    public string PackContentNotReached => Resources.PackContentNotReached;

    public string PackContentFailed => Resources.PackContentFailed;

    public string FormatPackContentSkipped(string name, string version, string reason)
        => string.Format(CultureInfo.CurrentCulture, Resources.PackContentSkippedFormat, name, version, reason);

    public string PackContentSkip => Resources.PackContentSkip;

    public string PackContentNameConfirm => Resources.PackContentNameConfirm;

    public string PackContentChooseName => Resources.PackContentChooseName;

    public string FormatPackContentEnables(string mods, string name)
        => string.Format(CultureInfo.CurrentCulture, Resources.PackContentEnablesFormat, mods, name);

    public string FormatPackContentChanged(string name, string files)
        => string.Format(CultureInfo.CurrentCulture, Resources.PackContentChangedFormat, name, files);

    public string FormatPackContentNameTitle(string name)
        => string.Format(CultureInfo.CurrentCulture, Resources.PackContentNameTitleFormat, name);

    public string FormatPackContentNotInstalled(string name, string version, string? reason)
        => string.Format(CultureInfo.CurrentCulture, Resources.PackContentNotInstalledFormat, name, version, reason);

    public string FormatPackIncompatible(string gameMin)
        => string.Format(CultureInfo.CurrentCulture, Resources.PackIncompatibleFormat, gameMin);

    public string FormatPackAboveGameMax(string gameMax)
        => string.Format(CultureInfo.CurrentCulture, Resources.PackAboveGameMaxFormat, gameMax);

    public string FormatPackMemberYanked(string modId, string version, string? reason)
    {
        var text = string.Format(CultureInfo.CurrentCulture, Resources.PackMemberYankedFormat, modId, version);
        return string.IsNullOrWhiteSpace(reason) ? text : $"{text} {reason}";
    }

    public string FormatPackMemberIncompatible(string modId, string version, string gameMin)
        => string.Format(CultureInfo.CurrentCulture, Resources.PackMemberIncompatibleFormat, modId, version, gameMin);

    public string FormatPackMemberAboveGameMax(string modId, string version, string gameMax)
        => string.Format(CultureInfo.CurrentCulture, Resources.PackMemberAboveGameMaxFormat, modId, version, gameMax);

    public string FormatPackIncomplete(int failed, int total)
        => string.Format(CultureInfo.CurrentCulture, Resources.PackIncompleteFormat, failed, total);

    public string FormatPackMemberUnlisted(string modId, string version)
        => string.Format(CultureInfo.CurrentCulture, Resources.PackMemberUnlistedFormat, modId, version);

    public string FormatPackMemberNotConfirmed(string modId, string version)
        => string.Format(CultureInfo.CurrentCulture, Resources.PackMemberNotConfirmedFormat, modId, version);

    public string FormatPackMemberUnresolved(string modId, string version)
        => string.Format(CultureInfo.CurrentCulture, Resources.PackMemberUnresolvedFormat, modId, version);

    public string FormatPackMemberFailed(string modId, string version, string? reason)
    {
        var text = string.Format(CultureInfo.CurrentCulture, Resources.PackMemberFailedFormat, modId, version);
        return string.IsNullOrWhiteSpace(reason) ? text : $"{text} {reason}";
    }

    public string FormatPackSuperseded(string packId)
        => string.Format(CultureInfo.CurrentCulture, Resources.PackSupersededFormat, packId);

    public string FormatPackDisputed(string? reason)
        => string.IsNullOrWhiteSpace(reason) ? Resources.PackDisputed : $"{Resources.PackDisputed} {reason}";

    public string FormatPackIndexStatusUnknown(string? reason)
        => string.IsNullOrWhiteSpace(reason) ? Resources.PackIndexStatusUnknown : $"{Resources.PackIndexStatusUnknown} {reason}";

    public string FormatInstallDownloading(string content)
        => string.Format(CultureInfo.CurrentCulture, Resources.InstallDownloadingFormat, content);

    public string FormatInstallPaused(string content)
        => string.Format(CultureInfo.CurrentCulture, Resources.InstallPausedFormat, content);

    public string FormatInstallExtracting(string content)
        => string.Format(CultureInfo.CurrentCulture, Resources.InstallExtractingFormat, content);

    public string FormatInstallConfiguring(string content)
        => string.Format(CultureInfo.CurrentCulture, Resources.InstallConfiguringFormat, content);

    public string FormatInstallFinishing(string content)
        => string.Format(CultureInfo.CurrentCulture, Resources.InstallFinishingFormat, content);

    public string FormatInstallStep(string status, int step, int stepCount)
        => string.Format(CultureInfo.CurrentCulture, Resources.InstallStepFormat, status, step, stepCount);

    public string FormatInstallSize(string done, string total)
        => string.Format(CultureInfo.CurrentCulture, Resources.InstallSizeFormat, done, total);

    public string FormatInstallSecondsLeft(int seconds)
        => string.Format(CultureInfo.CurrentCulture, Resources.InstallSecondsLeftFormat, seconds);

    public string FormatInstallMinutesLeft(int minutes)
        => string.Format(CultureInfo.CurrentCulture, Resources.InstallMinutesLeftFormat, minutes);

    public string InstallStop => Resources.InstallStop;

    public string InstallPause => Resources.InstallPause;

    public string InstallResume => Resources.InstallResume;

    public string InstallStopping => Resources.InstallStopping;

    public string InstallStoppingAfterMod => Resources.InstallStoppingAfterMod;

    public string InstallStopped => Resources.InstallStopped;

    public string FormatInstallRecoveryFolder(string folder)
        => string.Format(CultureInfo.CurrentCulture, Resources.InstallRecoveryFolderFormat, folder);

    public string FormatInstallStoppedAfter(int completed, int total)
        => string.Format(CultureInfo.CurrentCulture, Resources.InstallStoppedAfterFormat, completed, total);

    public string UpdateStopped => Resources.UpdateStopped;

    public string FormatUpdateStoppedAfter(int completed, int total)
        => string.Format(CultureInfo.CurrentCulture, Resources.UpdateStoppedAfterFormat, completed, total);

    public string InstallClosing => Resources.InstallClosing;

    public string CloseNowTitle => Resources.CloseNowTitle;

    public string CloseNowText => Resources.CloseNowText;

    public string CloseNowSavingHistory => Resources.CloseNowSavingHistory;

    public string CloseNowInstallWarning => Resources.CloseNowInstallWarning;

    public string FormatCloseNowGameBuildKeepWarning(string build)
        => string.Format(CultureInfo.CurrentCulture, Resources.CloseNowGameBuildKeepWarningFormat, build);

    public string CloseNowKeepWaiting => Resources.CloseNowKeepWaiting;

    public string CloseNowConfirm => Resources.CloseNowConfirm;

    public string LaunchShowDetails => Resources.LaunchShowDetails;

    public string LaunchOpenLog => Resources.LaunchOpenLog;

    public string LaunchNoOutput => Resources.LaunchNoOutput;

    public string LaunchGameCrashed => Resources.LaunchGameCrashed;

    public string FormatLaunchGameCrashedBy(string mod)
        => string.Format(CultureInfo.CurrentCulture, Resources.LaunchGameCrashedByFormat, mod);

    public string FormatLaunchStarting(string loader)
        => string.Format(CultureInfo.CurrentCulture, Resources.LaunchStartingFormat, loader);

    public string FormatLaunchStarted(string loader, string instance)
        => string.Format(CultureInfo.CurrentCulture, Resources.LaunchStartedFormat, loader, instance);

    public string FormatLaunchModBroke(string mod, string version, string loader)
        => string.Format(CultureInfo.CurrentCulture, Resources.LaunchModBrokeFormat, mod, version, loader);

    public string FormatLaunchModLikelyBroke(string mod, string version, string loader)
        => string.Format(CultureInfo.CurrentCulture, Resources.LaunchModLikelyBrokeFormat, mod, version, loader);

    public string FormatLaunchOtherModsNeedMissing(string mods)
        => string.Format(CultureInfo.CurrentCulture, Resources.LaunchOtherModsNeedMissingFormat, mods);

    public string FormatLaunchExitedEarly(string loader, int exitCode)
        => string.Format(CultureInfo.CurrentCulture, Resources.LaunchExitedEarlyFormat, loader, exitCode);

    public string FormatLaunchGameNotFound(string loader)
        => string.Format(CultureInfo.CurrentCulture, Resources.LaunchGameNotFoundFormat, loader);

    /// <summary>Why Windows blocked the file and where to look. A null file is one that the output did not name.</summary>
    public string FormatLaunchBlockedByApplicationControl(string? file)
        => (file is null ? Resources.LaunchBlockedUnnamedFile : string.Format(CultureInfo.CurrentCulture, Resources.LaunchBlockedFileFormat, file))
            + " " + Resources.LaunchBlockedByApplicationControl;

    public string FormatLaunchNotGameFolder(string folder)
        => string.Format(CultureInfo.CurrentCulture, Resources.LaunchNotGameFolderFormat, folder);

    public string FormatLaunchStoppedLoadingMods(string loader, int exitCode)
        => string.Format(CultureInfo.CurrentCulture, Resources.LaunchStoppedLoadingModsFormat, loader, exitCode);

    public string FormatLaunchLoaderTooOld(string loader, string build)
        => string.Format(CultureInfo.CurrentCulture, Resources.LaunchLoaderTooOldFormat, loader, build);

    public string FormatLaunchLoaderTooOldForKeptBuild(string loader, string build)
        => string.Format(CultureInfo.CurrentCulture, Resources.LaunchLoaderTooOldForKeptBuildFormat, loader, build);

    public string FormatLaunchLoaderTooOldForKeptBuildOffer(string loader, string failed, string build, string offer)
        => string.Format(CultureInfo.CurrentCulture, Resources.LaunchLoaderTooOldForKeptBuildOfferFormat, loader, failed, build, offer);

    public string FormatLaunchLoaderReleases(string loader)
        => string.Format(CultureInfo.CurrentCulture, Resources.LaunchLoaderReleasesFormat, loader);

    public string FormatLaunchExitCode(string exitCode)
        => string.Format(CultureInfo.CurrentCulture, Resources.LaunchExitCodeFormat, exitCode);

    public string FormatLaunchStoppedTitle(string loader)
        => string.Format(CultureInfo.CurrentCulture, Resources.LaunchStoppedTitleFormat, loader);

    public string FormatLaunchUnknownPlatformKey(string loader, string key)
        => string.Format(CultureInfo.CurrentCulture, Resources.LaunchUnknownPlatformKeyFormat, loader, key);

    public string FormatLaunchUnknownRuntime(string loader, string runtime)
        => string.Format(CultureInfo.CurrentCulture, Resources.LaunchUnknownRuntimeFormat, loader, runtime);

    public string FormatLaunchDotnetMissing(string loader)
        => string.Format(CultureInfo.CurrentCulture, Resources.LaunchDotnetMissingFormat, loader);

    public string FormatLaunchTargetMissing(string file, string loader)
        => string.Format(CultureInfo.CurrentCulture, Resources.LaunchTargetMissingFormat, file, loader);

    public string LaunchWindowsBuildWithoutWine => Resources.LaunchWindowsBuildWithoutWine;

    public string FormatLaunchWindowsBuildInPrefix(string prefix)
        => string.Format(CultureInfo.CurrentCulture, Resources.LaunchWindowsBuildInPrefixFormat, prefix);

    public string FormatLaunchPathOutsidePrefix(string path, string prefix)
        => string.Format(CultureInfo.CurrentCulture, Resources.LaunchPathOutsidePrefixFormat, path, prefix);

    public string FormatLaunchWrapperBusy(string wrapper)
        => string.Format(CultureInfo.CurrentCulture, Resources.LaunchWrapperBusyFormat, wrapper);

    public string FormatLaunchGameBuildMissing(string build, string folder)
        => string.Format(CultureInfo.CurrentCulture, Resources.LaunchGameBuildMissingFormat, build, folder);

    public string FormatLaunchOtherBuildRunning(string loader)
        => string.Format(CultureInfo.CurrentCulture, Resources.LaunchOtherBuildRunningFormat, loader);

    public string FormatLaunchLoaderTakesNoGamePath(string loader)
        => string.Format(CultureInfo.CurrentCulture, Resources.LaunchLoaderTakesNoGamePathFormat, loader);

    public string FormatLaunchLoaderConfigurationUnreadable(string file, string loader)
        => string.Format(CultureInfo.CurrentCulture, Resources.LaunchLoaderConfigurationUnreadableFormat, file, loader);

    public string FormatLaunchWrapperNeedsVariable(string loader, string flag, string wrapper)
        => string.Format(CultureInfo.CurrentCulture, Resources.LaunchWrapperNeedsVariableFormat, loader, flag, wrapper);

    public string FormatLaunchWrapperArguments(string wrapper, string loader)
        => string.Format(CultureInfo.CurrentCulture, Resources.LaunchWrapperArgumentsFormat, wrapper, loader);

    public string FormatLaunchWrapperRuntime(string loader, string wrapper)
        => string.Format(CultureInfo.CurrentCulture, Resources.LaunchWrapperRuntimeFormat, loader, wrapper);

    public string FormatLaunchRuntimeTitle(string channel)
        => string.Format(CultureInfo.CurrentCulture, Resources.LaunchRuntimeTitleFormat, channel);

    public string FormatLaunchRuntimeMissing(string loader, string channel, string wrapper)
        => string.Format(CultureInfo.CurrentCulture, Resources.LaunchRuntimeMissingFormat, loader, channel, wrapper);

    public string FormatLaunchRuntimeStillMissing(string version)
        => string.Format(CultureInfo.CurrentCulture, Resources.LaunchRuntimeStillMissingFormat, version);

    public string FormatLaunchRuntimeDownload(string channel)
        => string.Format(CultureInfo.CurrentCulture, Resources.LaunchRuntimeDownloadFormat, channel);

    public string LaunchRuntimeInstallStep => Resources.LaunchRuntimeInstallStep;

    public string LaunchRuntimeCheckStep => Resources.LaunchRuntimeCheckStep;

    public string LaunchRuntimeCheckAgain => Resources.LaunchRuntimeCheckAgain;

    public string FormatLaunchWrapperStopped(string wrapper, string loader)
        => string.Format(CultureInfo.CurrentCulture, Resources.LaunchWrapperStoppedFormat, wrapper, loader);

    public string LaunchDisableMod => Resources.LaunchDisableMod;

    public string FormatLaunchDisableMods(int count)
        => string.Format(CultureInfo.CurrentCulture, Resources.LaunchDisableModsFormat, count);

    public string FormatLaunchModDisabled(string mod)
        => string.Format(CultureInfo.CurrentCulture, Resources.LaunchModDisabledFormat, mod);

    public string FormatLaunchModsDisabled(int count)
        => string.Format(CultureInfo.CurrentCulture, Resources.LaunchModsDisabledFormat, count);

    public string FormatLaunchArgumentsHandoverFlag(string loader, string flag)
        => string.Format(CultureInfo.CurrentCulture, Resources.LaunchArgumentsHandoverFlagFormat, loader, flag);

    /// <summary>"Published 3 days ago", from an age that <see cref="FormatTimeAgo"/> wrote.</summary>
    public string FormatContentPublished(string age)
        => string.Format(CultureInfo.CurrentCulture, Resources.ContentPublishedFormat, age);

    public string FormatContentUpdatedOn(string date)
        => string.Format(CultureInfo.CurrentCulture, Resources.ContentUpdatedOnFormat, date);

    public string FormatInstanceGroupModpack(string name, string version)
        => string.Format(CultureInfo.CurrentCulture, Resources.InstanceGroupModpackFormat, name, version);

    public string FormatGameSaveUpdated(string time)
        => string.Format(CultureInfo.CurrentCulture, Resources.GameSaveUpdatedFormat, time);

    public string FormatGameSaveBuild(string build)
        => string.Format(CultureInfo.CurrentCulture, Resources.GameSaveBuildFormat, build);

    public string FormatGameSaveOlderBuild(string build, string installedBuild)
        => string.Format(CultureInfo.CurrentCulture, Resources.GameSaveOlderBuildFormat, build, installedBuild);

    public string FormatGameSaveBackedUp(string name, string path)
        => string.Format(CultureInfo.CurrentCulture, Resources.GameSaveBackedUpFormat, name, path);

    public string FormatGameSaveReplace(string name, string instance)
        => string.Format(CultureInfo.CurrentCulture, Resources.GameSaveReplaceFormat, name, instance);

    public string FormatGameSaveCopied(string name, string instance)
        => string.Format(CultureInfo.CurrentCulture, Resources.GameSaveCopiedFormat, name, instance);

    public string FormatGameSaveDeleted(string name)
        => string.Format(CultureInfo.CurrentCulture, Resources.GameSaveDeletedFormat, name);

    public string FormatGameSaveRenamed(string name, string newName)
        => string.Format(CultureInfo.CurrentCulture, Resources.GameSaveRenamedFormat, name, newName);

    public string FormatGameSaveNameInvalid(string suggestion)
        => string.Format(CultureInfo.CurrentCulture, Resources.GameSaveNameInvalidFormat, suggestion);

    public string FormatGameSaveShareRename(string name)
        => string.Format(CultureInfo.CurrentCulture, Resources.GameSaveShareRenameFormat, name);

    public string FormatGameSavesCopiedFromProfile(int count)
        => string.Format(CultureInfo.CurrentCulture, Resources.GameSavesCopiedFromProfileFormat, count);

    public string FormatGameSavesBackedUp(int count, string folder)
        => string.Format(CultureInfo.CurrentCulture, Resources.GameSavesBackedUpFormat, count, folder);

    public string FormatBackupBackedUp(string time)
        => string.Format(CultureInfo.CurrentCulture, Resources.BackupBackedUpFormat, time);

    public string FormatBackupDeleted(string time)
        => string.Format(CultureInfo.CurrentCulture, Resources.BackupDeletedFormat, time);

    public string FormatBackupReplaced(string time)
        => string.Format(CultureInfo.CurrentCulture, Resources.BackupReplacedFormat, time);

    public string FormatBackupMoved(string time)
        => string.Format(CultureInfo.CurrentCulture, Resources.BackupMovedFormat, time);

    public string FormatContentRemoveNotOwned(string modId)
        => string.Format(CultureInfo.CurrentCulture, Resources.ContentRemoveNotOwnedFormat, modId);

    public string FormatContentRemoveRequired(string modId, string dependents)
        => string.Format(CultureInfo.CurrentCulture, Resources.ContentRemoveRequiredFormat, modId, dependents);

    public string ContentRemoveUpdateRunning => Resources.ContentRemoveUpdateRunning;

    public string ConflictTitle => Resources.ConflictTitle;

    public string ConflictWhy => Resources.ConflictWhy;

    public string ConflictAgain => Resources.ConflictAgain;

    public string FormatConflictDeclared(string declarer, string other)
        => string.Format(CultureInfo.CurrentCulture, Resources.ConflictDeclaredFormat, declarer, other);

    public string FormatConflictRemove(string name)
        => string.Format(CultureInfo.CurrentCulture, Resources.ConflictRemoveFormat, name);

    public string FormatConflictOpenPage(string name)
        => string.Format(CultureInfo.CurrentCulture, Resources.ConflictOpenPageFormat, name);

    public string FormatConflictVersionUnknown(string name)
        => string.Format(CultureInfo.CurrentCulture, Resources.ConflictVersionUnknownFormat, name);

    public string FormatConflictPackMember(string name)
        => string.Format(CultureInfo.CurrentCulture, Resources.ConflictPackMemberFormat, name);

    public string FormatContentNeededByVehicle(string folder)
        => string.Format(CultureInfo.CurrentCulture, Resources.ContentNeededByVehicleFormat, folder);

    public string FormatContentNeededBySave(string folder)
        => string.Format(CultureInfo.CurrentCulture, Resources.ContentNeededBySaveFormat, folder);

    public string ContentDisableConfirm => Resources.ContentDisableConfirm;

    public string ContentDisable => Resources.ContentDisable;

    public string FormatContentManageConfirm(string name, string version)
        => string.Format(CultureInfo.CurrentCulture, Resources.ContentManageConfirmFormat, name, version);

    public string FormatContentManageMissing(string dependencies)
        => string.Format(CultureInfo.CurrentCulture, Resources.ContentManageMissingFormat, dependencies);

    public string FormatContentManageCannotInstall(string reason)
        => string.Format(CultureInfo.CurrentCulture, Resources.ContentManageCannotInstallFormat, reason);

    public string FormatContentManageNotOwned(string names)
        => string.Format(CultureInfo.CurrentCulture, Resources.ContentManageNotOwnedFormat, names);

    public string FormatContentManageInstallMissing(string releases)
        => string.Format(CultureInfo.CurrentCulture, Resources.ContentManageInstallMissingFormat, releases);

    public string FormatContentManageNotInstalled(string dependencies)
        => string.Format(CultureInfo.CurrentCulture, Resources.ContentManageNotInstalledFormat, dependencies);

    public string FormatManualInstallsReplaceWarning(string folderName)
        => string.Format(CultureInfo.CurrentCulture, Resources.ManualInstallsReplaceWarningFormat, folderName);

    public string FormatContentUpdateTo(string version)
        => string.Format(CultureInfo.CurrentCulture, Resources.ContentUpdateToFormat, version);

    public string FormatListingStepFix(int count)
        => string.Format(CultureInfo.CurrentCulture, Resources.ListingStepFixFormat, count);

    public string FormatShareItemIn(string item, string instance)
        => string.Format(CultureInfo.CurrentCulture, Resources.ShareItemInFormat, item, instance);

    public string FormatShareModVersion(string version)
        => string.Format(CultureInfo.CurrentCulture, Resources.ShareModVersionFormat, version);

    public string FormatShareLooksLike(string listing, string host)
        => string.Format(CultureInfo.CurrentCulture, Resources.ShareLooksLikeFormat, listing, host);

    public string FormatShareVersionOnline(string version)
        => string.Format(CultureInfo.CurrentCulture, Resources.ShareVersionOnlineFormat, version);

    public string ShareAsNewVersion => Resources.ShareAsNewVersion;

    public string FormatShareFolderTakenVehicle(string name)
        => string.Format(CultureInfo.CurrentCulture, Resources.ShareFolderTakenVehicleFormat, name);

    public string FormatShareFolderTakenSave(string name)
        => string.Format(CultureInfo.CurrentCulture, Resources.ShareFolderTakenSaveFormat, name);

    public string FormatShareNewVersionLine(string listing, string host)
        => string.Format(CultureInfo.CurrentCulture, Resources.ShareNewVersionLineFormat, listing, host);

    public string FormatShareSentenceTooLong(int length, int limit)
        => string.Format(CultureInfo.CurrentCulture, Resources.ShareSentenceTooLongFormat, length, limit);

    public string FormatShareIdHeld(string id)
        => string.Format(CultureInfo.CurrentCulture, Resources.ShareIdHeldFormat, id);

    public string FormatListingStillMissing(string names)
        => string.Format(CultureInfo.CurrentCulture, Resources.ListingStillMissingFormat, names);

    public string FormatShareFieldsToFix(string fields)
        => string.Format(CultureInfo.CurrentCulture, Resources.ShareFieldsToFixFormat, fields);

    public string FormatListingDependencyNumber(int number)
        => string.Format(CultureInfo.CurrentCulture, Resources.ListingDependencyNumberFormat, number);

    public string FormatListingDescriptionImageNumber(int number)
        => string.Format(CultureInfo.CurrentCulture, Resources.ListingDescriptionImageNumberFormat, number);

    public string FormatContentByAuthor(string authors)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(authors);
        return string.Format(CultureInfo.CurrentCulture, Resources.ContentByAuthorFormat, authors);
    }

    public string FormatPreferenceSaveError(string error)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(error);
        return string.Format(CultureInfo.CurrentCulture, Resources.PreferenceSaveErrorFormat, error);
    }

    public string UnexpectedErrorHint => Resources.UnexpectedErrorHint;

    public string UnexpectedErrorCopyDetails => Resources.UnexpectedErrorCopyDetails;

    public string UnexpectedErrorReport => Resources.UnexpectedErrorReport;

    public string UnexpectedErrorCopied => Resources.UnexpectedErrorCopied;

    public string UnexpectedErrorCopyFailed => Resources.UnexpectedErrorCopyFailed;

    private static string PreviewDisplayName(CultureInfo culture)
        => culture.NativeName is { Length: > 0 } name ? culture.TextInfo.ToUpper(name[0]) + name[1..] : culture.Name;

    private SupportedCulture? ResolveSupportedCulture(string? cultureName)
    {
        if (string.IsNullOrWhiteSpace(cultureName))
            return null;

        try
        {
            return ResolveSupportedCulture(CultureInfo.GetCultureInfo(cultureName));
        }
        catch (CultureNotFoundException)
        {
            return null;
        }
    }

    private SupportedCulture? ResolveSupportedCulture(CultureInfo culture)
    {
        for (var candidate = culture; candidate != CultureInfo.InvariantCulture; candidate = candidate.Parent)
        {
            var match = _cultures.FirstOrDefault(item =>
                string.Equals(item.Name, candidate.Name, StringComparison.OrdinalIgnoreCase));
            if (match is not null)
                return match;
        }

        return null;
    }

    private void SetCulture(SupportedCulture? culture)
    {
        culture ??= English;
        Resources.Culture = culture.Culture;
        CultureInfo.CurrentUICulture = culture.Culture;

        if (ReferenceEquals(_selectedCulture, culture))
            return;

        _selectedCulture = culture;
        OnPropertyChanged(string.Empty);
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
