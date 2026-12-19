using System.Text.Json;
using KyivElectroWidget.Core.Models;
using KyivElectroWidget.Core.Services;

namespace KyivElectroWidget.Tests;

public sealed class SavedLocationsTests
{
    [Fact]
    public void SavedLocationProfile_FormatsLabelsForCityAddressAndRegionGroup()
    {
        var parentsCity = new SavedLocationProfile(
            Id: "loc-1",
            CustomLabel: "Батьки",
            ProviderId: "kyiv-city",
            SubQueue: "19.1",
            StreetId: 911,
            StreetName: "вул. Хрещатик",
            HouseId: 55093,
            HouseName: "1/2");

        Assert.True(parentsCity.IsCityAddress);
        Assert.Equal("Батьки", parentsCity.TaskbarLabel);
        Assert.Equal("Батьки • вул. Хрещатик, 1/2 (гр. 19.1)", parentsCity.PopupHeaderTitle);
        Assert.Equal("Батьки\nвул. Хрещатик, 1/2\nГрупа відключень: 19.1 (ДТЕК КЕМ)", parentsCity.PopupFullToolTip);
        Assert.Equal("Батьки — Хрещатик 1/2 (гр. 19.1)", parentsCity.MenuTitle);

        var unlabeledCity = parentsCity with { CustomLabel = null };
        Assert.Equal("Хрещатик 1/2 (19.1)", unlabeledCity.TaskbarLabel);
        Assert.Equal("вул. Хрещатик, 1/2 (гр. 19.1)", unlabeledCity.PopupHeaderTitle);
        Assert.Equal("вул. Хрещатик, 1/2\nГрупа відключень: 19.1 (ДТЕК КЕМ)", unlabeledCity.PopupFullToolTip);

        var friendsRegion = new SavedLocationProfile(
            Id: "loc-2",
            CustomLabel: "Друзі",
            ProviderId: "kyiv",
            SubQueue: "5.1");

        Assert.False(friendsRegion.IsCityAddress);
        Assert.Equal("Друзі", friendsRegion.TaskbarLabel);
        Assert.Equal("Друзі • Група 5.1", friendsRegion.PopupHeaderTitle);
        Assert.Equal("Друзі\nКиївська область — Група 5.1 (ДТЕК КРЕМ)", friendsRegion.PopupFullToolTip);
        Assert.Equal("Друзі — Київська обл., гр. 5.1", friendsRegion.MenuTitle);
    }

    [Fact]
    public void SavedLocationBook_MigratesLegacyV130CityAddress()
    {
        var locations = new List<SavedLocationProfile>();
        string? activeId = null;

        var migrated = SavedLocationBook.TryMigrateLegacyCityAddress(
            locations,
            providerMode: "kyiv-city",
            cityStreetId: 121,
            cityStreetName: "вул. Велика Васильківська",
            cityHouseId: 59732,
            cityHouseName: "100",
            cityResolvedQueue: "31.1",
            ref activeId);

        Assert.NotNull(migrated);
        Assert.Single(locations);
        Assert.Equal(migrated.Id, activeId);
        Assert.Equal("31.1", migrated.SubQueue);
    }

    [Fact]
    public void SavedLocationBook_UpsertEditAndRemoveActive_FallsBackCleanly()
    {
        var locations = new List<SavedLocationProfile>();

        var home = SavedLocationBook.Upsert(locations, new SavedLocationProfile(
            "", "Дім", "kyiv-city", "19.1", 911, "вул. Хрещатик", 55093, "1/2"));
        var parents = SavedLocationBook.Upsert(locations, new SavedLocationProfile(
            "", "Батьки", "kyiv", "5.1"));
        var friends = SavedLocationBook.Upsert(locations, new SavedLocationProfile(
            "", "Друзі", "kyiv-city", "31.1", 121, "вул. Велика Васильківська", 59732, "100"));

        Assert.Equal(3, locations.Count);

        // Edit label of parents
        var updatedParents = SavedLocationBook.Upsert(locations, parents with { CustomLabel = "Батьки (Ірпінь)" });
        Assert.Equal(3, locations.Count);
        Assert.Equal("Батьки (Ірпінь)", locations[1].CustomLabel);

        // Remove active (home) -> falls back to next remaining (updatedParents)
        var afterFirstRemove = SavedLocationBook.Remove(locations, home.Id, "kyiv-city", "19.1", home.Id);
        Assert.True(afterFirstRemove.Removed);
        Assert.Equal(updatedParents.Id, afterFirstRemove.NewActiveLocationId);
        Assert.Equal("kyiv", afterFirstRemove.NewProviderMode);
        Assert.Equal("5.1", afterFirstRemove.NewSubQueue);

        // Remove remaining two -> falls back to default Kyiv Region 5.1
        var afterSecond = SavedLocationBook.Remove(locations, afterFirstRemove.NewActiveLocationId, "kyiv", "5.1", updatedParents.Id);
        Assert.Equal(friends.Id, afterSecond.NewActiveLocationId);

        var afterLast = SavedLocationBook.Remove(locations, friends.Id, "kyiv-city", "31.1", friends.Id);
        Assert.Null(afterLast.NewActiveLocationId);
        Assert.Equal("kyiv", afterLast.NewProviderMode);
        Assert.Equal("5.1", afterLast.NewSubQueue);
    }

    [Fact]
    public void SavedLocationBook_EnsurePrimaryAndSecondaryEdits_NeverOverwritePrimary()
    {
        var locations = new List<SavedLocationProfile>();
        string? activeId = null;

        // 1. User initially had primary region group 2.1 (not yet in SavedLocations)
        var primary = SavedLocationBook.EnsurePrimaryLocation(
            locations,
            currentProviderMode: "kyiv",
            currentSubQueue: "2.1",
            cityStreetId: null,
            cityStreetName: null,
            cityHouseId: null,
            cityHouseName: null,
            cityResolvedQueue: null,
            ref activeId);

        Assert.Single(locations);
        Assert.True(primary.IsPrimary);
        Assert.Equal("2.1", primary.SubQueue);
        Assert.Equal(primary.Id, activeId);
        Assert.StartsWith("★ Основна:", primary.ListTitle);

        // 2. Adding secondary location "Друзі" (3.1) preserves primary 2.1
        var friends = SavedLocationBook.Upsert(locations, new SavedLocationProfile(
            "", "Друзі", "kyiv", "3.1", IsPrimary: false));

        Assert.Equal(2, locations.Count);
        Assert.True(locations[0].IsPrimary);
        Assert.Equal("2.1", locations[0].SubQueue);
        Assert.False(friends.IsPrimary);
        Assert.Equal("3.1", friends.SubQueue);

        // 3. Editing "Друзі" group from 3.1 to 4.2 leaves primary 2.1 untouched
        var editedFriends = SavedLocationBook.Upsert(locations, friends with { SubQueue = "4.2" });
        Assert.Equal("4.2", editedFriends.SubQueue);
        Assert.False(editedFriends.IsPrimary);
        Assert.True(locations[0].IsPrimary);
        Assert.Equal("2.1", locations[0].SubQueue);

        // 4. Explicitly switching primary via SetPrimary moves IsPrimary cleanly
        Assert.True(SavedLocationBook.SetPrimary(locations, editedFriends.Id));
        Assert.False(locations[0].IsPrimary);
        Assert.True(locations[1].IsPrimary);
    }

    [Fact]
    public void SavedLocationBook_CrossRegion_CherkasyPrimaryWithKyivCityAndRegionFriends()
    {
        var locations = new List<SavedLocationProfile>();
        string? activeId = null;

        var cherkasyPrimary = SavedLocationBook.EnsurePrimaryLocation(
            locations,
            currentProviderMode: "cherkasy",
            currentSubQueue: "3.1",
            cityStreetId: null,
            cityStreetName: null,
            cityHouseId: null,
            cityHouseName: null,
            cityResolvedQueue: null,
            ref activeId);

        Assert.True(cherkasyPrimary.IsPrimary);
        Assert.True(cherkasyPrimary.IsCherkasy);
        Assert.Equal("cherkasy", cherkasyPrimary.ProviderId);
        Assert.Equal("Черкаси 3.1", cherkasyPrimary.TaskbarLabel);
        Assert.Equal("Черга 3.1", cherkasyPrimary.PopupHeaderTitle);
        Assert.Equal("Черкаси, ч. 3.1", cherkasyPrimary.MenuTitle);
        Assert.Equal("Черкаська область — Черга 3.1 (АТ «Черкасиобленерго»)", cherkasyPrimary.PopupFullToolTip);

        var kyivFriend = SavedLocationBook.Upsert(locations, new SavedLocationProfile(
            "", "Друзі (Київ)", "kyiv-city", "19.1", 911, "вул. Хрещатик", 55093, "1/2", IsPrimary: false));
        var kyivRegionParents = SavedLocationBook.Upsert(locations, new SavedLocationProfile(
            "", "Батьки", "kyiv", "5.1", IsPrimary: false));

        Assert.Equal(3, locations.Count);
        Assert.Equal("cherkasy", locations[0].ProviderId);
        Assert.True(locations[0].IsPrimary);
        Assert.Equal("kyiv-city", kyivFriend.ProviderId);
        Assert.Equal("kyiv", kyivRegionParents.ProviderId);
    }

    [Fact]
    public void SavedLocationProfile_CityAddressDisplayModes_FormatsAllThreeOptions()
    {
        var baseCity = new SavedLocationProfile(
            Id: "city-1",
            CustomLabel: null,
            ProviderId: "kyiv-city",
            SubQueue: "19.1",
            StreetId: 911,
            StreetName: "вул. Хрещатик",
            HouseId: 55093,
            HouseName: "22");

        // 1. AddressAndGroup (default)
        Assert.Equal(CityAddressDisplayMode.AddressAndGroup, baseCity.AddressDisplayMode);
        Assert.Equal("Хрещатик 22 (19.1)", baseCity.TaskbarLabel);
        Assert.Equal("вул. Хрещатик, 22 (гр. 19.1)", baseCity.PopupHeaderTitle);
        Assert.Equal("Хрещатик 22 (гр. 19.1)", baseCity.MenuTitle);

        // 2. GroupOnly
        var groupOnly = baseCity with { AddressDisplayMode = CityAddressDisplayMode.GroupOnly };
        Assert.Equal("Київ 19.1", groupOnly.TaskbarLabel);
        Assert.Equal("Група 19.1", groupOnly.PopupHeaderTitle);
        Assert.Equal("м. Київ, гр. 19.1", groupOnly.MenuTitle);

        var labeledGroupOnly = groupOnly with { CustomLabel = "Дім" };
        Assert.Equal("Дім", labeledGroupOnly.TaskbarLabel);
        Assert.Equal("Дім • Група 19.1", labeledGroupOnly.PopupHeaderTitle);
        Assert.Equal("Дім — м. Київ, гр. 19.1", labeledGroupOnly.MenuTitle);

        // 3. AddressOnly
        var addressOnly = baseCity with { AddressDisplayMode = CityAddressDisplayMode.AddressOnly };
        Assert.Equal("Хрещатик 22", addressOnly.TaskbarLabel);
        Assert.Equal("вул. Хрещатик, 22", addressOnly.PopupHeaderTitle);
        Assert.Equal("Хрещатик 22", addressOnly.MenuTitle);

        var labeledAddressOnly = addressOnly with { CustomLabel = "Офіс" };
        Assert.Equal("Офіс", labeledAddressOnly.TaskbarLabel);
        Assert.Equal("Офіс • вул. Хрещатик, 22", labeledAddressOnly.PopupHeaderTitle);
        Assert.Equal("Офіс — Хрещатик 22", labeledAddressOnly.MenuTitle);

        // JSON round-trip preserves enum string
        string json = JsonSerializer.Serialize(groupOnly);
        Assert.Contains("GroupOnly", json);
        var deserialized = JsonSerializer.Deserialize<SavedLocationProfile>(json);
        Assert.NotNull(deserialized);
        Assert.Equal(CityAddressDisplayMode.GroupOnly, deserialized!.AddressDisplayMode);
    }
}
