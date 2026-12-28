using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using Borea.Core.Instances;
using Borea.Core.Listings;
using Borea.Core.Mods;
using Borea.Core.Sharing;
using CommunityToolkit.Mvvm.Input;

namespace Borea.App.ViewModels;

/// <summary>A vehicle or a save that the player shares from the instance page, with what Borea read from it.</summary>
/// <param name="LastAuthor">The authors and license of the player's last new listing, which a share starts with, or null.</param>
/// <param name="SharedEntry">What this computer last published from the folder, or null.</param>
/// <param name="InstalledListingId">The listing that the item was installed from, or null.</param>
internal sealed record GameSaveShareStart(Guid InstanceId, GameSaveEntry Entry, GameFolderContent Content, ContentShare Proposal, SharedContentAuthor? LastAuthor, SharedContentEntry? SharedEntry = null, string? InstalledListingId = null);

/// <summary>
/// A new vehicle or save listing (RFC 0085): the editor starts with the dependencies Borea proposes, shows what it could not map,
/// and saves the archive of the folder. Until a share host exists, the player attaches the archive to a release of their own.
/// </summary>
public sealed partial class ListingEditor
{
    private GameSaveShareStart? _share;
    private (string File, GameSaveArchive Archive)? _savedArchive;

    public bool IsVehicleOrSave => Type is ListingFolders.VehicleType or ListingFolders.SaveType;

    public bool HasShare => _share is not null;

    public string ForumsHint => IsVehicleOrSave ? Localization.ListingForumsOptionalHint : Localization.ListingForumsHint;

    public string GameHint => IsVehicleOrSave ? Localization.ListingGameMinFromArchiveHint : Localization.ListingGameHint;

    public bool IsVehicle => Type == ListingFolders.VehicleType;

    public bool IsSave => Type == ListingFolders.SaveType;

    /// <summary>The type whose icon stands in for the picture in the preview.</summary>
    public ContentType PreviewType => IsPack ? ContentType.ModPack : IsVehicle ? ContentType.Vehicle : IsSave ? ContentType.Save : ContentType.Mod;

    public string IntroText => IsShareStep ? Localization.ShareFlowIntro : IsVehicleOrSave ? Localization.ListingShareIntro : Localization.ListingIntro;

    public string IdHint => IsVehicleOrSave ? Localization.ListingShareIdHint : Localization.ListingIdHint;

    public string GameMaxHint => IsVehicleOrSave ? Localization.ListingShareGameMaxHint : Localization.ListingGameMaxHint;

    public string DependenciesHint => IsVehicleOrSave ? Localization.ListingShareDependenciesHint : Localization.ListingDependenciesHint;

    /// <summary>What Borea could not map to one loaded mod with a valid id, one line each.</summary>
    public ObservableCollection<string> ShareNotes { get; } = [];

    public IReadOnlyList<string> ShareExtraFiles => _share?.Content.ExtraFiles ?? [];

    public bool HasShareExtraFiles => ShareExtraFiles.Count > 0;

    public string? ShareArchiveText => _savedArchive is { } saved
        ? Localization.FormatListingShareArchiveSaved(saved.File, saved.Archive.Sha256, MainViewModel.SizeText(saved.Archive.Size))
        : null;

    /// <summary>
    /// Opens the share steps on a new document of the type, named after meta.toml, with the proposed dependencies. It carries no game_min, which the index takes from the archive.
    /// A listing that the player chose before the item makes the share a new version of it at once.
    /// </summary>
    internal void StartShare(GameSaveShareStart share)
    {
        StartOver();
        _source = null;
        _archive = null;
        ArchiveText = null;
        Load(new ListingDraft
        {
            Type = share.Entry.Kind == GameSaveKind.Vehicle ? ListingFolders.VehicleType : ListingFolders.SaveType,
            Id = ListingShareId.From(share.Content.Name),
            Name = share.Content.Name,
            Authors = share.LastAuthor?.Authors ?? [],
            License = share.LastAuthor?.License ?? string.Empty,
            Dependencies = share.Proposal.Dependencies,
        });
        _share = share;
        ShareFlowStep = ShareFlowStep.Describe;
        Step = ListingStep.Share;
        if (ShareTargetOf(share) is { } target)
        {
            _shareListing = target;
            Id = target.Id;
        }

        LookUpShareListing(share);
        LoadShareScreenshots(share);
        RefreshShare();
        StartShareHosts();
        Refresh();
    }

    private void ForgetShare()
    {
        _share = null;
        _shareListing = null;
        _isShareListingClaimed = false;
        _askedShareListing = null;
        _declinedShareListings.Clear();
        _refusedShareId = null;
        _savedArchive = null;
        _choseOtherLicense = false;
        HasFormBehindShareChoose = false;
        _shareHosts = [];
        _hasReadShareHosts = false;
        ShareHostStatus = "stable";
        ShareIdError = null;
        IsShareMoreOptionsOpen = false;
        ForgetShareHostRun();
        ForgetSharePictures();
        ForgetShareScreenshots();
        RefreshShare();
    }

    private void RefreshShare()
    {
        MainViewModel.Arrange(ShareNotes, _share?.Proposal.Notes.Select(NoteText).ToList() ?? []);
        OnPropertyChanged(nameof(HasShare));
        OnPropertyChanged(nameof(ShareExtraFiles));
        OnPropertyChanged(nameof(HasShareExtraFiles));
        OnPropertyChanged(nameof(ShareArchiveText));
        OnPropertyChanged(nameof(ShareStatusChoices));
        OnPropertyChanged(nameof(SelectedShareStatus));
        OnPropertyChanged(nameof(IsNewVersionShare));
        OnPropertyChanged(nameof(IsAskingShareListing));
        OnPropertyChanged(nameof(ShowsShareFields));
        OnPropertyChanged(nameof(ShowsShareAsNewListing));
        OnPropertyChanged(nameof(ShowsPreviewCard));
        OnPropertyChanged(nameof(ShareLooksLikeText));
        OnPropertyChanged(nameof(ShareVersionOnlineText));
        OnPropertyChanged(nameof(ShareAsNewVersionText));
        OnPropertyChanged(nameof(ShareIsDifferentText));
        OnPropertyChanged(nameof(ShareDescribeHeading));
        OnPropertyChanged(nameof(ShareSentenceExample));
        OnPropertyChanged(nameof(ShareModsHint));
        OnPropertyChanged(nameof(ShareItemText));
        OnPropertyChanged(nameof(ShareNewVersionText));
        OnPropertyChanged(nameof(ShareLicenseChoices));
        RefreshLicenseChoice();
        RefreshShareSteps();
        RefreshShareSummary();
        RefreshShareHostRows();
        RefreshSharePictures();
    }

    [RelayCommand]
    private async Task SaveShareArchiveAsync()
    {
        if (_share is not { } share)
            return;

        // The publish step says it in place, and the full form has no line for it, so there the toast of the save says it.
        if (IsShareStep && IsSharePublish)
        {
            ShowsShareGameRunning = _owner.Services is { } services && _owner.IsGameRunning(services);
            if (ShowsShareGameRunning)
                return;
        }

        if (await _owner.SaveShareArchiveAsync(share) is { } saved && _share == share)
        {
            _savedArchive = saved;
            OnPropertyChanged(nameof(ShareArchiveText));
        }
    }

    private string NoteText(ContentShareNote note) => note.Kind switch
    {
        ContentShareNoteKind.NotProvided => Localization.FormatListingShareNotProvided(IdsText(note.Ids)),
        ContentShareNoteKind.DisabledProvider => Localization.FormatListingShareDisabledProvider(note.Mods[0], IdsText(note.Ids)),
        ContentShareNoteKind.InvalidFolder => Localization.FormatListingShareInvalidFolder(note.Mods[0], IdsText(note.Ids)),
        ContentShareNoteKind.SharedId => Localization.FormatListingShareSharedId(IdsText(note.Ids), string.Join(", ", note.Mods)),
        _ => Localization.FormatListingShareUnreadableFile(_share is { } share && note.Path is { } path ? _owner.ShortSharePath(share.InstanceId, path) : string.Empty),
    };

    private string IdsText(IEnumerable<ContentId> ids) => string.Join(", ", ids.Select(id => Localization.FormatListingShareContentId(KindName(id.Kind), id.Id)));

    private string KindName(ContentIdKind kind) => kind switch
    {
        ContentIdKind.Part => Localization.ListingShareKindPart,
        ContentIdKind.SubstancePhase => Localization.ListingShareKindSubstance,
        ContentIdKind.Character => Localization.ListingShareKindCharacter,
        ContentIdKind.Body => Localization.ListingShareKindBody,
        _ => Localization.ListingShareKindSystem,
    };
}
