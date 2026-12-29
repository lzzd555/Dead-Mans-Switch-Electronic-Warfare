using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace DMS.ElectronicWarfare;

internal sealed partial class EWInstallationBuilder
{
    private const string Rack = "DMS_FacilityDataRack";
    private const string Screen = "DMS_ConsoleDouble_Nara";
    private const string Desk = "DMS_ConsoleSingle_Neutral";
    private const string Machine = "DMS_Building_Machine_Medium";
    private const string Transformer = "DMS_Building_Eletric_Medium";
    private const string Lockers = "DMS_Personallocker_Large";
    private const string Locker = "DMS_Personallocker";
    private const string Bench = "DMS_Benches";
    private const string Water = "DMS_Waterdispenser";
    private const string Air = "DMS_Airpurifier";
    private enum WorkArea { Control, Records, Workshop, Stores, Crew, Power }

    // Local footprints start at the left end of a wall. Z increases into the
    // room. Each piece specifies its lower-left occupied tile and facing (NESW).
    // The last row immediately in front of a suite stays open for access.
    private readonly record struct Piece(string DefName, int X, int Z, int Turn = 0);
    private sealed record Suite(int Width, int Depth, params Piece[] Pieces);

    // The paired console seats and facing table seats follow DMS_VaultStation.
    // No actual host, key reader or hackable console is introduced by a suite.
    private static readonly Suite BenchRow = new(2, 1, new Piece(Bench, 0, 0));
    private static readonly Suite DispatchDesk = new(5, 2,
        new(Screen, 0, 0), new(Desk, 2, 0), new(Rack, 4, 0, 3),
        new("Stool", 0, 1, 2), new("Stool", 2, 1, 2));
    private static readonly Suite DutyDesk = new(2, 2,
        new(Screen, 0, 0), new("Stool", 0, 1, 2));
    private static readonly Suite FileBank = new(4, 4,
        new(Rack, 0, 0, 1), new(Rack, 0, 2, 1), new(Rack, 3, 0, 3), new(Rack, 3, 2, 3));
    private static readonly Suite FilePair = new(4, 1, new(Rack, 0, 0), new(Rack, 2, 0));
    private static readonly Suite IndexDesk = new(3, 2,
        new(Rack, 0, 0), new(Desk, 2, 0), new("Stool", 2, 1, 2));

    // Garage-style service line, inspection position and tool lockers. Passive
    // machine scenery only; no production benches, fuel or weapon caches.
    private static readonly Suite TestBench = new(5, 2,
        new(Machine, 0, 0), new(Desk, 3, 0), new("Stool", 3, 1, 2), new(Locker, 4, 0));
    private static readonly Suite RepairBay = new(5, 3,
        new(Machine, 0, 0, 1), new(Lockers, 4, 0, 3), new(Screen, 1, 0));
    private static readonly Suite MotorBay = new(4, 1, new(Machine, 0, 0), new(Locker, 3, 0));
    private static readonly Suite Switchgear = new(6, 1,
        new(Transformer, 0, 0), new(Machine, 3, 0));
    private static readonly Suite TransformerBay = new(3, 1, new Piece(Transformer, 0, 0));

    // AncientCorps garage and depot layouts pair wall cabinets and shelving
    // across a service aisle. Keep the shelves empty; Supply owns all rewards.
    private static readonly Suite PartsAisle = new(6, 2,
        new("Shelf", 0, 0, 1), new("Shelf", 5, 0, 3), new(Lockers, 1, 0));
    private static readonly Suite StockCounter = new(4, 1,
        new("Shelf", 0, 0), new(Desk, 2, 0), new(Locker, 3, 0));
    private static readonly Suite KitLockers = new(3, 1, new Piece(Lockers, 0, 0));
    private static readonly Suite BreakTable = new(2, 3,
        new("Table1x2c", 0, 1, 1), new(Bench, 0, 0), new(Bench, 0, 2, 2));
    private static readonly Suite WaitingArea = new(4, 1, new(Bench, 0, 0), new(Water, 3, 0));
    private static readonly Suite ChangingRoom = new(4, 1, new(Lockers, 0, 0), new(Air, 3, 0));

    // A complete bank, bench or work cell is rotated as one object. Existing
    // equipment is inert unless it is a real cabinet placed by ConnectPower.
    private static readonly Suite SignalStation = new(6, 2,
        new("AncientDisplayBank", 0, 0), new(Screen, 3, 0), new(Rack, 5, 0, 3),
        new("Stool", 1, 1, 2), new("Stool", 4, 1, 2));
    private static readonly Suite CommandTable = new(4, 3,
        new(Bench, 0, 0), new(Bench, 2, 0), new("Table1x2c", 0, 1, 1), new("Table1x2c", 2, 1, 1),
        new(Bench, 0, 2, 2), new(Bench, 2, 2, 2));
    private static readonly Suite RelayStation = new(4, 2,
        new(Rack, 0, 0), new(Screen, 2, 0), new(Air, 0, 1), new("Stool", 2, 1, 2));
    private static readonly Suite GuardStation = new(5, 2,
        new(Lockers, 0, 0), new(Screen, 3, 0), new("Stool", 3, 1, 2));
    private static readonly Suite DualConsole = new(3, 2,
        new(Screen, 0, 0), new(Desk, 2, 0), new("Stool", 0, 1, 2), new("Stool", 2, 1, 2));
    private static readonly Suite DiagnosticPanel = new(3, 1, new Piece("AncientDisplayBank", 0, 0));
    private static readonly Suite Partition = new(3, 1, new Piece("AncientLockerBank", 0, 0));
    private static readonly Suite PartitionRack = new(3, 1, new Piece("AncientSystemRack", 0, 0, 1));
    private static readonly Suite ServerRow = new(6, 2,
        new("AncientSystemRack", 0, 0, 1), new("AncientSystemRack", 3, 0, 1),
        new(Rack, 0, 1), new(Rack, 2, 1), new(Rack, 4, 1));
    private static readonly Suite CooledBank = new(4, 2,
        new(Rack, 0, 0, 2), new(Rack, 2, 0, 2), new("AncientSystemRack", 0, 1, 1), new(Air, 3, 1));
    private static readonly Suite TapeLine = new(5, 1,
        new("AncientSystemRack", 0, 0, 1), new(Rack, 3, 0));
    private static readonly Suite MapTable = new(4, 2,
        new("Table1x2c", 0, 0, 1), new(Screen, 2, 0), new("Stool", 1, 1, 2), new("Stool", 3, 1, 2));
    private static readonly Suite ToolRow = new(5, 1,
        new(Machine, 0, 0), new("DMS_MachineCabinetDestroyed", 3, 0));
    private static readonly Suite PrintCell = new(5, 2,
        new("DMS_TableMachinePrinterDestroyed", 0, 0), new(Desk, 3, 0),
        new("Stool", 3, 1, 2), new(Locker, 4, 0));
    private static readonly Suite ServiceBay = new(5, 3,
        new("AncientMechGestator", 1, 0), new(Locker, 0, 0), new(Desk, 4, 0),
        new("Stool", 4, 1, 2), new("AncientMilitaryCrate", 0, 2));
    private static readonly Suite ChargeRail = new(6, 1,
        new("AncientBasicRecharger", 0, 0), new("AncientBasicRecharger", 3, 0));
    private static readonly Suite Press = new(5, 3, new Piece("AncientMachine", 0, 0));
    private static readonly Suite Converter = new(4, 2, new Piece("AncientEquipmentBlocks", 0, 0));
    private static readonly Suite CoolantLine = new(5, 1,
        new("AncientStorageCylinder", 0, 0), new(Transformer, 2, 0));
    private static readonly Suite Tanks = new(2, 2,
        new("AncientStorageCylinder", 0, 0), new("AncientStorageCylinder", 0, 1, 2));
    private static readonly Suite WetLab = new(5, 2,
        new("DMS_LabReactorDestroyed", 0, 0), new("DMS_TableArtifuscleDestroyed", 2, 0),
        new("AncientStorageCylinder", 3, 1));
    private static readonly Suite Surgery = new(4, 3,
        new("AncientOperatingTable", 0, 0), new("AncientOperatingTable", 3, 0),
        new("AncientKitchenSink", 1, 0), new(Locker, 2, 0));
    private static readonly Suite MedStation = new(3, 2,
        new("AncientOperatingTable", 0, 0), new("AncientStorageCylinder", 1, 0), new(Air, 2, 1));
    private static readonly Suite OldBunks = new(5, 2,
        new("AncientBed", 0, 0), new(Locker, 1, 0), new("AncientBed", 2, 0),
        new(Locker, 3, 0), new("AncientBed", 4, 0));
    private static readonly Suite Quarter = new(3, 2,
        new("AncientBed", 0, 0), new(Locker, 1, 0), new("AncientBed", 2, 0));
    private static readonly Suite Galley = new(5, 1,
        new("AncientRefrigerator", 0, 0), new("AncientOven", 1, 0), new("AncientStove", 2, 0),
        new("AncientKitchenSink", 3, 0), new(Water, 4, 0));
    private static readonly Suite Quartermaster = new(5, 2,
        new("Shelf", 0, 0), new("Table1x2c", 2, 0, 1), new(Desk, 4, 0), new("Stool", 4, 1, 2),
        new("AncientMilitaryCrate", 0, 1));
    private static readonly Suite SecureRow = new(5, 2,
        new("AncientLockerBank", 0, 0), new("Shelf", 3, 0), new("AncientMilitaryCrate", 3, 1),
        new("AncientMilitaryCrate", 4, 1));
    private static readonly Suite CargoRow = new(4, 2,
        new("AncientLockerBank", 0, 0), new(Locker, 3, 0),
        new("Shelf", 0, 1), new("AncientCrate", 2, 1), new("AncientCrate", 3, 1));
    private static readonly Suite PartsRow = new(5, 1, new("AncientLockerBank", 0, 0), new("Shelf", 3, 0));
    private static readonly Suite Pallets = new(3, 2,
        new("AncientCrate", 0, 0), new("AncientCrate", 1, 0), new("AncientCrate", 2, 0),
        new("AncientCrate", 0, 1), new("AncientCrate", 1, 1));
    private static readonly Suite Armament = new(3, 1,
        new("AncientMilitaryCrate", 0, 0), new("AncientMilitaryCrate", 1, 0), new("AncientMilitaryCrate", 2, 0));
    private static readonly Suite CasePair = new(2, 1, new("AncientCrate", 0, 0), new("AncientCrate", 1, 0));
    private static readonly Suite CompactShelf = new(2, 1, new Piece("Shelf", 0, 0));
    private static readonly Suite CompactRack = new(2, 1, new Piece(Rack, 0, 0));
    private static readonly Suite StaffLockers = new(2, 1, new(Locker, 0, 0), new(Locker, 1, 0));

    // First piece on the wall, equipment islands in the middle, then smaller
    // flank sections. The percentage is a soft target for occupied cells.
    private sealed record Program(int Density, Suite Wall, Suite Island, params Suite[] Flanks);
    private static readonly Program
        Signals = new(34, SignalStation, DualConsole, RelayStation, PartitionRack, TapeLine, DiagnosticPanel),
        Watch = new(29, GuardStation, DutyDesk, ChangingRoom, DiagnosticPanel, WaitingArea, KitLockers),
        Briefing = new(32, DispatchDesk, CommandTable, DiagnosticPanel, FilePair, WaitingArea, Partition),
        Logistics = new(32, Quartermaster, MapTable, StockCounter, Partition, PartsRow, WaitingArea),
        Records = new(43, IndexDesk, FileBank, FilePair, TapeLine, PartitionRack, Partition),
        Processing = new(44, SignalStation, ServerRow, CooledBank, TapeLine, PartitionRack, FilePair),
        Intelligence = new(37, DispatchDesk, MapTable, TapeLine, DiagnosticPanel, PartitionRack, FilePair),
        PrintRoom = new(36, PrintCell, Converter, MapTable, ToolRow, Partition, DiagnosticPanel),
        Calibration = new(36, TestBench, RepairBay, Switchgear, ToolRow, DiagnosticPanel, MotorBay),
        Fabrication = new(39, ToolRow, Press, TestBench, Converter, Switchgear, KitLockers),
        MechRepair = new(39, RepairBay, ServiceBay, ChargeRail, ToolRow, MotorBay, Partition),
        TissueLab = new(36, WetLab, Surgery, MedStation, Tanks, CoolantLine, Partition),
        Armoury = new(44, SecureRow, CargoRow, Armament, PartsRow, KitLockers, Partition),
        TransitDepot = new(42, StockCounter, CargoRow, PartsRow, Pallets, Partition, KitLockers),
        Warehouse = new(45, PartsAisle, Pallets, CargoRow, PartsRow, KitLockers, Partition),
        Mess = new(34, Galley, CommandTable, BreakTable, WaitingArea, ChangingRoom, Partition),
        Bunks = new(37, OldBunks, Quarter, ChangingRoom, KitLockers, Partition, WaitingArea),
        Ward = new(33, MedStation, Surgery, Quarter, Partition, Tanks, ChangingRoom),
        Changing = new(31, ChangingRoom, BenchRow, WaitingArea, Partition, KitLockers, Quarter),
        Substation = new(32, Switchgear, Converter, TransformerBay, CoolantLine, PartitionRack, MotorBay),
        Cooling = new(33, CoolantLine, Tanks, TransformerBay, Converter, PartitionRack, DutyDesk),
        Charging = new(33, ChargeRail, Switchgear, MotorBay, TransformerBay, ToolRow, KitLockers);
}
