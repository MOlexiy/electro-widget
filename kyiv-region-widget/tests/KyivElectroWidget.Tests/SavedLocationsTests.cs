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
        Assert.Equal("Хрещатик 1/2", unlabeledCity.TaskbarLabel);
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
        Assert.Equal("Друзі — Область, гр. 5.1", friendsRegion.MenuTitle);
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
}
