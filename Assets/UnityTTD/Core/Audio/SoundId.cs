namespace UnityTTD.Core
{
    public enum SoundId
    {
        Click,
        Build,
        BuildRail,
        Demolish,
        Error,
        Cash,
        SteamDeparture,
        DieselDeparture,
        BusDeparture,
        TruckDeparture,
        Crossing,
        Breakdown,
        News,
        GoodYear,
        BadYear,
        Applause,
        Explosion,
        TrainCrash,
        ElectricDeparture,
        MonorailDeparture,
        MaglevDeparture,
        Tunnel,
        PropellerTakeoff,
        JetTakeoff,
        HelicopterTakeoff,
        Touchdown,
        CargoShipHorn,
        FerryHorn,
        FactoryWhistle,
        MineHeadgear,
        PowerSpark,
        Sheep,
        Cow,
        Horse,
        Sawmill,
    }

    /// <summary>Sounds the player can switch off together.</summary>
    public enum SoundGroup
    {
        ButtonsAndBuilding,
        Vehicles,
        LevelCrossings,
        News,
        Disasters,
        /// <summary>Industries at work and farm animals.</summary>
        Ambient,
    }
}
