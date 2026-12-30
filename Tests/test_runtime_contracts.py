from pathlib import Path
import unittest
import xml.etree.ElementTree as ET


ROOT = Path(__file__).resolve().parents[1]


class RuntimeContractTests(unittest.TestCase):
    def test_nartex_ghost_head_bypasses_fortified_pawn_graphic_cache(self):
        source_path = (
            ROOT / "Source/DMS.ElectronicWarfare/Patches/Patch_NARTexGhostHead.cs"
        )
        self.assertTrue(source_path.is_file(), source_path)
        source = source_path.read_text()
        self.assertIn("typeof(HumanlikeMechUtility)", source)
        self.assertIn('nameof(HumanlikeMechUtility.GetHeadGraphic)', source)
        self.assertIn('"DMS_Mech_Ghost"', source)
        self.assertIn('"DanielLBY.DeadManSwitch.SynNARTex"', source)
        self.assertIn('"Things/Synthroid/Ghost/NARTex/head"', source)
        self.assertIn("GraphicDatabase.Get<Graphic_Multi>", source)
        self.assertIn("ref Graphic __result", source)

    def test_ghost_has_explicit_syn_fa_alias_and_transparent_head(self):
        alias_path = ROOT / "Defs/Compatibility/EW_GhostSynFACompat.xml"
        patch_path = ROOT / "Patches/EW_GhostSynFACompat.xml"
        source_path = ROOT / "Source/DMS.ElectronicWarfare/Patches/Patch_NARTexGhostHead.cs"
        self.assertTrue(alias_path.is_file(), alias_path)
        self.assertTrue(patch_path.is_file(), patch_path)

        alias = ET.parse(alias_path).getroot().find(
            "DMS_SynFA_Compat.SynFaRaceAliasDef"
        )
        self.assertIsNotNone(alias)
        self.assertEqual("DMS_Mech_Ghost", alias.findtext("race"))
        self.assertEqual("DMS_Mech_Lady", alias.findtext("baseRace"))
        self.assertEqual("DanielLBY.DeadManSwitch.Syn.FA", alias.get("MayRequire"))

        patch = ET.parse(patch_path).getroot()
        find_mod = patch.find("Operation[@Class='PatchOperationFindMod']")
        # FindMod gates on the About.xml display name; a packageId here silently
        # no-ops the entire patch (found in game 2026-12-11: the hair/brow
        # redirects never applied and Ghost kept Lady's stock FA art).
        self.assertEqual(
            "The Dead Man's Switch - Synthetic Facial Animation",
            find_mod.findtext("mods/li"),
        )
        replacements = {
            operation.findtext("xpath"): operation.find("value")[0].text
            for operation in patch.findall(
                ".//li[@Class='PatchOperationReplace']"
            )
        }
        self.assertFalse(
            any("HumanlikeMechExtension" in xpath for xpath in replacements),
            "Static XML must not hide the head unless the runtime alias marker exists",
        )
        # New SynFA injects missing layers at startup based on their original
        # texPath. Replacing the registry key would draw both hair styles.
        node_op = next(op for op in patch.findall(".//match[@Class='PatchOperationAdd']")
                       if op.find("value/nodeClass") is not None)
        self.assertIn("SynFA_DMS_Mech_GhostTree", node_op.findtext("xpath"))
        for path in ("Things/Pawn/Synthroid/Hair/Lady/", "Things/Pawn/Lady/Hair/"):
            self.assertIn(path, node_op.findtext("xpath"))
        self.assertEqual(node_op.findtext("value/nodeClass"), "DMS.ElectronicWarfare.Rendering.EWGhostHeadLayer")
        self.assertFalse(any("PawnRenderTreeDef" in xpath for xpath in replacements))
        src = ROOT / "Source/DMS.ElectronicWarfare"
        layer = (src / "Rendering/EWGhostHeadLayer.cs").read_text()
        for name in ("Default", "hair-back", "hair-up"):
            self.assertIn(f'"{name}" => "Things/Pawn/Ghost/Hair/{name}"', layer)
        self.assertIn("Color.white", layer)
        brow = patch.find(".//value/FacialAnimation.BrowTypeDef")
        self.assertEqual(brow.findtext("raceName"), "DMS_Mech_Ghost")
        self.assertEqual(brow.findtext("texPath"), "Things/Pawn/Ghost/Brows/Normal")
        self.assertEqual(brow.findtext("colorMode"), "whiteColor")
        self.assertEqual(brow.findtext("enableUnisexTexPath"), "true")
        self.assertFalse(any("Synthetic_BrowNormal" in xpath for xpath in replacements))
        hook = (src / "Patches/Patch_EWGhostBrows.cs").read_text()
        self.assertIn(brow.findtext("defName"), hook)
        self.assertIn("Synthetic_BrowNormal", hook)
        self.assertIn("DMS_Mech_Ghost", hook)
        self.assertIn("Finalizer", hook)
        self.assertIn("faceType.SetValue(__state.controller, __state.original)", hook)
        self.assertEqual(
            "Things/Pawn/Ghost/Brows/Normal",
            replacements.get(
                "Defs/FacialAnimation.BrowTypeDef[defName='Ghost_BrowNormal']/texPath"
            ),
            "The cloned Lady brow def must be redirected to Ghost's own brow art",
        )
        # colorMode is pinned to whiteColor so the baked-in purple brows are
        # drawn untinted instead of being multiplied by the pawn's hair color.
        brow_color_xpath = (
            "Defs/FacialAnimation.BrowTypeDef[defName='Ghost_BrowNormal']/colorMode"
        )
        color_ops = [
            c
            for c in patch.findall(".//li[@Class='PatchOperationConditional']")
            if c.findtext("xpath") == brow_color_xpath
        ]
        self.assertEqual(1, len(color_ops))
        for branch in ("match", "nomatch"):
            op = color_ops[0].find(branch)
            self.assertIsNotNone(op, branch)
            self.assertEqual("whiteColor", op.find("value")[0].text, branch)
        conditionals = patch.findall(".//li[@Class='PatchOperationConditional']")
        self.assertTrue(
            any(c.findtext("xpath") == "Defs/FacialAnimation.BrowTypeDef[defName='Ghost_BrowNormal']" for c in conditionals),
            "The brow redirect must be gated on the cloned def actually existing",
        )

        source = source_path.read_text()
        self.assertIn('"DanielLBY.DeadManSwitch.Syn.FA"', source)
        self.assertIn("Things/Pawn/Synthroid/HeadEmpty/Empty", source)
        self.assertIn("Things/Pawn/Maiden/HeadEmpty/Empty", source)
        self.assertIn("SynFA_Alias_DMS_Mech_Ghost", source)
        self.assertIn("SynFA_DMS_Mech_GhostTree", source)
        self.assertIn("GenDefDatabase.GetDefSilentFail", source)

    def test_ghost_hair_is_a_selectable_synfa_style_with_its_own_dye(self):
        defs = ET.parse(ROOT / "Defs/Compatibility/EW_GhostSynFACompat.xml")
        patch = ET.parse(ROOT / "Patches/EW_GhostSynFACompat.xml")
        hair = defs.find("HairDef[defName='DMS_Hair_Ghost_Universal']")
        self.assertEqual(hair.get("MayRequire"), "DanielLBY.DeadManSwitch.Syn.FA")
        self.assertEqual(hair.findtext("styleGender"), "Any")
        self.assertIsNone(hair.find("modExtensions/li[@Class='DMS_SynFA_Compat.SynFaDefaultHairExtension']"))
        self.assertEqual(hair.findtext("texPath"), "Things/Pawn/Ghost/Hair/Default")
        for field in ("initialHairDefName", "correspondingHairDefName"):
            op = next(op for op in patch.findall(".//li[@Class='PatchOperationReplace']")
                      if op.find(f"value/{field}") is not None)
            self.assertIn("raceDefName='DMS_Mech_Ghost'", op.findtext("xpath"))
            self.assertEqual(op.findtext(f"value/{field}"), hair.findtext("defName"))
        shader = hair.findtext("overrideShaderTypeDef")
        for kind in ("ShaderTypeDef", "ShaderDef"):
            self.assertEqual(defs.find(f"{kind}[defName='{shader}']").get("MayRequire"), hair.get("MayRequire"))
        fragment = defs.findtext(f"ShaderDef[defName='{shader}']/shaderProgram/fragmentShaderFileName")
        self.assertTrue((ROOT / "Shaders" / fragment).is_file())
        self.assertIsNotNone(patch.find(".//li[@Class='DMS.ElectronicWarfare.Rendering.JobGiver_EWGhostHairDye']"))

    def test_ghost_style_exception_changes_only_the_ideology_check(self):
        src = ROOT / "Source/DMS.ElectronicWarfare"
        rules = (src / "Rendering/EWGhostHair.cs").read_text()
        self.assertIn("nameof(PawnStyleItemChooser.WantsToUseStyle)", rules)
        self.assertIn("nameof(IdeoStyleTracker.GetFrequency)", rules)
        self.assertIn("frequency != StyleItemFrequency.Never", rules)
        self.assertIn("item is not HairDef", rules)
        self.assertIn("EWGhostHair.IsGhost(pawn) && EWGhostHair.IsUniversal(hair)", rules)
        self.assertIn("hair.defName == EWGhostHair.Name && EWGhostHair.IsSynthroid(pawn)", rules)
        self.assertNotIn("SetFrequency(", rules)
        self.assertIn("return base.TryGiveJob(pawn)", rules)
        agent = (src / "Comps/CompEWIndependentAgent.cs").read_text()
        self.assertIn('Scribe_Values.Look(ref ghostHairInitialized, "ewGhostHairInitialized")', agent)
        self.assertIn("if (ghostHairInitialized ||", agent)
        self.assertIn("ghostHairInitialized = true", agent)

    def test_ce_compat_adjusts_cloak_armor_and_release_ranges(self):
        # 2026-12-11: soft CE compatibility. Cloak armor is derived from its recipe
        # materials (Plasfiber 100 + Hyperweave 50 = 2:1) on the CE material scale
        # (plasfiber 0.5/0.07/0.03 per DMS's own CE layer, hyperweave 1.0/1.5/0.2 per
        # CE core), at DMS tactical-cloak tailoring grade (multiplier 6):
        # sharp 4.0 / blunt 3.3 / heat 0.5. Release ranges move into the sniper
        # ballpark (DMS AMR 48 / CE core snipers 62-75). Verified against the local
        # CE copy: its verb patches only gate Verb_ShootCE, so custom Verb subclasses
        # keep vanilla verbProperties.range semantics.
        patch_path = ROOT / "Patches/EW_CECompat.xml"
        self.assertTrue(patch_path.is_file(), patch_path)
        patch = ET.parse(patch_path).getroot()
        find_mod = patch.find("Operation[@Class='PatchOperationFindMod']")
        self.assertIsNotNone(find_mod)
        self.assertEqual("Combat Extended", find_mod.findtext("mods/li"))
        replacements = {
            op.findtext("xpath"): op.find("value")[0].text
            for op in find_mod.findall(".//li[@Class='PatchOperationReplace']")
            if "statBases/ArmorRating" in op.findtext("xpath") or op.findtext("xpath").endswith("/range")
        }
        # 6 scalar replacements (armor x3 + ranges x3); section ④ adds two more
        # PatchOperationReplace ops (tools / inspector tab) that are covered by
        # test_ghost_ce_race_data_follows_lady_baseline instead.
        self.assertEqual(6, len(replacements))
        cloak_sharp = 'Defs/ThingDef[defName="DMS_EW_Apparel_StealthCloak"]/statBases/ArmorRating_Sharp'
        cloak_blunt = 'Defs/ThingDef[defName="DMS_EW_Apparel_StealthCloak"]/statBases/ArmorRating_Blunt'
        cloak_heat = 'Defs/ThingDef[defName="DMS_EW_Apparel_StealthCloak"]/statBases/ArmorRating_Heat'
        self.assertEqual("4.0", replacements[cloak_sharp])
        self.assertEqual("3.3", replacements[cloak_blunt])
        self.assertEqual("0.5", replacements[cloak_heat])
        marker = 'Defs/ThingDef[defName="DMS_EW_Lance_OpticMarker"]/verbs/li/range'
        hijacker = 'Defs/ThingDef[defName="DMS_EW_Lance_TurretHijacker"]/verbs/li/range'
        belt = 'Defs/ThingDef[@Name="DMS_EW_BeltBase"]/verbs/li[verbClass="DMS.ElectronicWarfare.Verbs.Verb_LaunchEWBeacon"]/range'
        self.assertEqual("60", replacements[marker])
        self.assertEqual("55", replacements[hijacker])
        self.assertEqual("55", replacements[belt])
        # The two melee-range lances (1.49) must stay out of the CE patch.
        self.assertFalse(any("ServoFuser" in x or "ProtocolOverrider" in x for x in replacements))

    def test_find_mod_gates_use_display_names_not_package_ids(self):
        # Verse.ModLister.HasActiveModWithName compares the About.xml <name>
        # string exactly; a reverse-DNS packageId never matches, and with no
        # <nomatch> branch the whole operation silently "succeeds" as a no-op.
        import re
        from pathlib import Path as _Path
        package_id = re.compile(r"^[A-Za-z0-9_]+(\.[A-Za-z0-9_]+)+$")
        for patch_file in sorted((_Path(ROOT) / "Patches").glob("*.xml")):
            for mod_entry in ET.parse(patch_file).getroot().iter("mods"):
                for li in mod_entry.findall("li"):
                    self.assertIsNone(
                        package_id.match(li.text or ""),
                        f"{patch_file.name}: FindMod entry '{li.text}' looks like a packageId; use the mod's display name",
                    )

    def test_hediffs_with_custom_comps_use_hediff_with_comps(self):
        for path in (ROOT / "Defs" / "HediffDefs").glob("*.xml"):
            for hediff in ET.parse(path).getroot().iter("HediffDef"):
                comps = hediff.find("comps")
                if comps is not None and len(comps):
                    def_name = hediff.findtext("defName", path.name)
                    hediff_class = hediff.findtext("hediffClass")
                    # 自定义 hediffClass 放行：DMS.ElectronicWarfare.Hediffs.* 下的类
                    # （如动态钉 1% 效率的 Hediff_EWHackedImplant）均继承 HediffWithComps，comps 照常 tick。
                    self.assertTrue(
                        hediff_class == "HediffWithComps"
                        or hediff_class.startswith("DMS.ElectronicWarfare.Hediffs."),
                        f"{def_name} declares comps but cannot tick them",
                    )

    def test_drone_belt_uses_a_two_target_deployment_job(self):
        root = ET.parse(ROOT / "Defs" / "ThingDefs_Apparel" / "EW_DroneBelts.xml")
        verb = root.find(".//ThingDef[@Name='DMS_EW_BeltBase']/verbs/li")
        self.assertEqual("true", verb.findtext("targetable"))
        self.assertEqual("true", verb.findtext("targetParams/canTargetLocations"))
        source = (
            ROOT
            / "Source"
            / "DMS.ElectronicWarfare"
            / "Verbs"
            / "Verb_LaunchEWBeacon.cs"
        ).read_text()
        self.assertIn("DMS_EW_DeployDrone", source)
        self.assertIn("targetB", source)
        self.assertIn("CurrentDestination", source)

        job = ET.parse(ROOT / "Defs" / "JobDefs" / "EW_Jobs.xml")
        self.assertEqual(
            "DMS.ElectronicWarfare.Jobs.JobDriver_EWDeployDrone",
            job.findtext(".//JobDef/driverClass"),
        )

    def test_drone_beacon_scans_immediately_after_spawn(self):
        source = (
            ROOT
            / "Source"
            / "DMS.ElectronicWarfare"
            / "Comps"
            / "CompEWDroneBeacon.cs"
        ).read_text()
        self.assertIn("ScanAndApply();", source)
        self.assertIn("aura scan", source)

    def test_drone_deployment_has_half_second_warmup(self):
        root = ET.parse(ROOT / "Defs" / "ThingDefs_Apparel" / "EW_DroneBelts.xml")
        verb = root.find(".//ThingDef[@Name='DMS_EW_BeltBase']/verbs/li")
        self.assertEqual(0.5, float(verb.findtext("warmupTime")))

    def test_drone_beacon_is_selectable_and_damageable_without_blocking_cells(self):
        root = ET.parse(ROOT / "Defs" / "ThingDefs_Misc" / "EW_DroneBeacons.xml")
        base = root.find(".//ThingDef[@Name='DMS_EW_BeaconBase']")
        self.assertEqual("true", base.findtext("selectable"))
        self.assertEqual("true", base.findtext("useHitPoints"))
        self.assertEqual("Standable", base.findtext("passability"))
        self.assertEqual("false", base.findtext("alwaysHaulable"))
        self.assertGreater(int(base.findtext("statBases/MaxHitPoints")), 0)
        self.assertEqual(0, float(base.findtext("statBases/Flammability")))

    def test_apparel_verbs_resolve_their_equipment_source(self):
        verb_paths = (
            "Verbs/Verb_LaunchEWBeacon.cs",
            "Verbs/Verb_UseEWLance.cs",
            "Verbs/Verb_UseEWOpticMarker.cs",
            "Verbs/Verb_UseEWTurretHijack.cs",
        )
        source_root = ROOT / "Source" / "DMS.ElectronicWarfare"
        for relative_path in verb_paths:
            source = (source_root / relative_path).read_text()
            self.assertTrue(
                "EquipmentSource" in source or "ReloadableCompSource" in source,
                relative_path,
            )
            self.assertNotIn("caster as ThingWithComps", source, relative_path)

    def test_drone_belt_uses_the_apparel_reloadable_owner_directly(self):
        source = (
            ROOT
            / "Source"
            / "DMS.ElectronicWarfare"
            / "Verbs"
            / "Verb_LaunchEWBeacon.cs"
        ).read_text()
        self.assertIn("ReloadableCompSource", source)

    def test_drone_belt_uses_normal_waist_layer_with_shared_directional_sprites(self):
        root = ET.parse(
            ROOT / "Defs" / "ThingDefs_Apparel" / "EW_DroneBelts.xml"
        )
        apparel = root.find(".//ThingDef[@Name='DMS_EW_BeltBase']/apparel")
        graphics = apparel.find("wornGraphicData")
        self.assertEqual("true", graphics.findtext("renderUtilityAsPack"))
        self.assertEqual("Belt", apparel.findtext("layers/li"))
        draw_data = apparel.find("drawData")
        # With no drawData, Pack mode draws South behind the pawn at layer -3.
        self.assertIsNotNone(draw_data)
        self.assertIsNone(draw_data.find(".//layer"))
        for direction in ("north", "south", "east", "west"):
            self.assertIsNone(graphics.find(f"{direction}/scale"), direction)
            self.assertIsNone(graphics.find(f"{direction}/offset"), direction)

    def test_stealth_cloak_keeps_progress_on_hediff_and_cleans_up_on_unequip(self):
        # Progress-bar model: the reconstitution progress is the severity of the
        # reconstitution hediff, which the engine saves with the pawn. The cloak comp
        # keeps no save state of its own and removes both hediffs on unequip.
        comp_root = ROOT / "Source" / "DMS.ElectronicWarfare"
        source = (comp_root / "Comps" / "CompEWStealthCloak.cs").read_text()
        self.assertNotIn("PostExposeData", source)
        self.assertNotIn("Scribe_", source)
        self.assertIn("reconstitution.Severity = 0f", source)
        self.assertIn("override void Notify_Unequipped(Pawn pawn)", source)
        self.assertIn("RemoveHediff(pawn, Props.cloakHediff)", source)
        self.assertIn("RemoveHediff(pawn, Props.reconstitutionHediff)", source)
        self.assertIn("Props.alertRadius", source)
        # Cloak breaks on non-idle/non-AttackStatic jobs and on non-warmup busy stances
        # (such as post-shot cooldown). Aiming (Stance_Warmup) preserves stealth until the
        # exact tick a verb fires (Patch_Pawn_NotifyUsedVerb_Cloak -> NotifyWearerUsedVerb).
        # Wait_MaintainPosture is the vanilla 1.7 standing idle job; CE environments hand
        # it to drafted-idle wearers, so without it in the whitelist the cloak never
        # charges there (2026-12-13 live-log diagnosis).
        self.assertIn(
            "jobDef != JobDefOf.Goto && jobDef != JobDefOf.Wait_Combat && jobDef != JobDefOf.Wait\n"
            "            && jobDef != JobDefOf.Wait_MaintainPosture && jobDef != JobDefOf.AttackStatic",
            source,
        )
        self.assertIn("stance is Stance_Busy && !(stance is Stance_Warmup) && !IsDoorOpeningStance(stance)", source)
        self.assertIn("private static bool IsDoorOpeningStance(Stance stance)", source)
        self.assertIn("cooldown.verb != null", source)
        self.assertIn("!cooldown.neverAimWeapon", source)
        self.assertIn("targetThing is Building_Door", source)
        self.assertIn("Fortified.CompBuildingMover", source)
        self.assertIn("public void NotifyWearerUsedVerb(Pawn wearer, Verb verb)", source)

        verb_patch = (comp_root / "Patches" / "Patch_Pawn_NotifyUsedVerb_Cloak.cs").read_text(encoding="utf-8")
        self.assertIn(
            "[HarmonyPatch(typeof(Pawn), nameof(Pawn.Notify_UsedVerb), new[] { typeof(Pawn), typeof(Verb) })]",
            verb_patch,
        )
        self.assertIn("cloak.NotifyWearerUsedVerb(wearer, verb);", verb_patch)

        cloak_xml = (ROOT / "Defs" / "ThingDefs_Apparel" / "EW_StealthCloak.xml").read_text(encoding="utf-8")
        hediff_xml = (ROOT / "Defs" / "HediffDefs" / "EW_StealthCloaked.xml").read_text(encoding="utf-8")
        zh_apparel = (ROOT / "Languages" / "ChineseSimplified" / "DefInjected" / "ThingDef" / "EW_Apparel.xml").read_text(encoding="utf-8")
        zh_hediffs = (ROOT / "Languages" / "ChineseSimplified" / "DefInjected" / "HediffDef" / "EW_Hediffs.xml").read_text(encoding="utf-8")
        self.assertIn("aim", cloak_xml.lower())
        self.assertIn("aim", hediff_xml.lower())
        self.assertIn("door", cloak_xml.lower())
        self.assertIn("door", hediff_xml.lower())
        self.assertIn("瞄准", zh_apparel)
        self.assertIn("瞄准", zh_hediffs)
        self.assertIn("通过门", zh_apparel)
        self.assertIn("通过门", zh_hediffs)

        progress = (comp_root / "HediffComps" / "HediffComp_EWReconstitution.cs").read_text()
        self.assertIn("parent.Severity = Mathf.Min(1f, parent.Severity + 1f / FullChargeTicks)", progress)
        self.assertNotIn("Scribe_", progress)

    def test_hex_camo_is_bound_only_to_the_two_invisibility_effects(self):
        node_class = "DMS.ElectronicWarfare.Rendering.CamoNodeProperties"
        bindings = []
        for path in (ROOT / "Defs/HediffDefs").glob("*.xml"):
            for hediff in ET.parse(path).findall("HediffDef"):
                for node in hediff.findall(f"renderNodeProperties/li[@Class='{node_class}']"):
                    bindings.append(hediff.findtext("defName"))
                    self.assertEqual(hediff.findtext(
                        "comps/li[@Class='HediffCompProperties_Invisibility']/visibleToPlayer"
                    ), "true")
        self.assertCountEqual(bindings, ["DMS_EW_H_ActiveCamouflage", "DMS_EW_H_StealthCloaked"])

        program = ET.parse(ROOT / "Defs/Effects/EW_OpticalCamo.xml").find(
            "ShaderDef[defName='DMS_EW_OpticalCamo']/shaderProgram"
        )
        self.assertEqual(program.findtext("depthWrite"), "false")
        for stage in ("vertex", "fragment"):
            shader = ROOT / "Shaders" / program.findtext(stage + "ShaderFileName")
            self.assertTrue(shader.is_file(), shader)

    def test_active_camo_wins_even_if_the_cloak_was_equipped_first(self):
        source = (ROOT / "Source/DMS.ElectronicWarfare/Rendering/OpticalCamo.cs").read_text()
        self.assertIn("pawnType = RenderNodePawnType.Any", source)
        self.assertIn("!parms.flags.FlagSet(PawnRenderFlags.Invisible)", source)
        self.assertIn(
            "set.GetFirstHediffOfDef(CamoDefOf.DMS_EW_H_ActiveCamouflage) "
            "?? set.GetFirstHediffOfDef(CamoDefOf.DMS_EW_H_StealthCloaked)",
            " ".join(source.split()),
        )
        self.assertIn("return node.hediff == winner", source)

    def test_beacon_drone_item_reloads_and_crafts_drone_belts(self):
        beacons = ET.parse(ROOT / "Defs" / "ThingDefs_Misc" / "EW_DroneBeacons.xml")
        item = beacons.find(".//ThingDef[defName='DMS_EW_BeaconDrone']")
        self.assertIsNotNone(item)
        self.assertEqual("Things/Building/DroneBeacon/Beacon_Unlit", item.findtext("graphicData/texPath"))
        self.assertEqual("10", item.findtext("costList/Steel"))
        self.assertEqual("5", item.findtext("costList/Chemfuel"))
        self.assertEqual("1", item.findtext("costList/ComponentIndustrial"))
        self.assertEqual("TableMachining", item.findtext("recipeMaker/recipeUsers/li"))
        self.assertEqual("DMS_EW_Basis", item.findtext("recipeMaker/researchPrerequisite"))
        self.assertEqual("5000", item.findtext("statBases/WorkToMake"))

        belts = ET.parse(ROOT / "Defs" / "ThingDefs_Apparel" / "EW_DroneBelts.xml")
        base = belts.find(".//ThingDef[@Name='DMS_EW_BeltBase']")
        self.assertEqual(
            {"Tungsteel": "40", "ComponentStamped": "2", "DMS_EW_BeaconDrone": "3", "ComponentSpacer": "2"},
            {child.tag: child.text for child in base.find("costList")},
        )
        self.assertEqual("15000", base.findtext("statBases/WorkToMake"))
        self.assertEqual("TableMachining", base.findtext("recipeMaker/recipeUsers/li"))
        reload_comp = base.find("comps/li[@Class='RimWorld.CompProperties_ApparelReloadable']")
        self.assertEqual("DMS_EW_BeaconDrone", reload_comp.findtext("ammoDef"))

    def test_research_tree_uses_mech_basis_and_dms_expeditional_tiers(self):
        research = ET.parse(ROOT / "Defs" / "ResearchProjectDefs" / "EW_Research.xml")
        projects = {rp.findtext("defName"): rp for rp in research.findall("ResearchProjectDef") if rp.findtext("defName")}
        self.assertEqual(
            {"DMS_EW_Basis", "DMS_EW_AdvancedLances", "DMS_EW_CooperativeIFF", "DMS_EW_BioSignal", "DMS_EW_GhostProject"},
            set(projects),
        )

        basis_prereqs = [li.text for li in projects["DMS_EW_Basis"].findall("prerequisites/li")]
        self.assertEqual(["DMS_MechBasis", "MicroelectronicsBasics"], basis_prereqs)

        # The two one-shot lances moved to their own project; Fabrication doubles as the
        # research that lets the player build the fabrication bench they are crafted at.
        advanced = projects["DMS_EW_AdvancedLances"]
        self.assertEqual("DMS_EW_BaseResearch", advanced.get("ParentName"))
        self.assertEqual(["DMS_EW_Basis", "Fabrication"], [li.text for li in advanced.findall("prerequisites/li")])
        lances = ET.parse(ROOT / "Defs" / "ThingDefs_Apparel" / "EW_Lances.xml")
        lance_base = lances.find(".//ThingDef[@Name='DMS_EW_LanceBase']")
        self.assertEqual("DMS_EW_AdvancedLances", lance_base.findtext("recipeMaker/researchPrerequisite"))
        self.assertEqual("FabricationBench", lance_base.findtext("recipeMaker/recipeUsers/li"))

        # 2026-12-04 用户定稿：协同式识别由封存 II 移入管制（去括号注记）；
        # 脑机科技（BioSignal，原生物信号识别）留在封存 II，前置加幽灵特务计划。
        iff = projects["DMS_EW_CooperativeIFF"]
        self.assertEqual("DMS_ExpeditionalKnowledge", iff.findtext("tab"))
        self.assertEqual("DMS_Restricted", iff.findtext("knowledgeCategory"))
        self.assertEqual(["DMS_EW_Basis"], [li.text for li in iff.findall("prerequisites/li")])

        brain_machine = projects["DMS_EW_BioSignal"]
        self.assertEqual("DMS_ExpeditionalKnowledge", brain_machine.findtext("tab"))
        self.assertEqual("DMS_Sealed", brain_machine.findtext("knowledgeCategory"))
        self.assertEqual(
            ["DMS_EW_Basis", "DMS_EW_GhostProject"],
            [li.text for li in brain_machine.findall("prerequisites/li")],
        )

        ghost = projects["DMS_EW_GhostProject"]
        self.assertEqual("DMS_ExpeditionalKnowledge", ghost.findtext("tab"))
        self.assertEqual("DMS_Restricted", ghost.findtext("knowledgeCategory"))
        self.assertEqual(["DMS_Hybrid"], [li.text for li in ghost.findall("prerequisites/li")])

        cloak = ET.parse(ROOT / "Defs" / "ThingDefs_Apparel" / "EW_StealthCloak.xml")
        self.assertEqual("DMS_EW_GhostProject", cloak.findtext(".//recipeMaker/researchPrerequisite"))
        self.assertEqual(
            {"Plasfiber": "100", "Hyperweave": "50", "ComponentStamped": "2", "ComponentSpacer": "2"},
            {child.tag: child.text for child in cloak.find(".//ThingDef[defName='DMS_EW_Apparel_StealthCloak']/costList")},
        )
        ghost_recipe = ET.parse(ROOT / "Defs" / "RecipeDefs" / "EW_GhostRecipes.xml")
        self.assertEqual("DMS_EW_GhostProject", ghost_recipe.findtext(".//researchPrerequisite"))
        self.assertEqual(
            {
                "Artifuscle": "120",
                "Plasfiber": "80",
                "Tungsteel": "40",
                "ComponentStamped": "4",
                "ComponentSpacer": "4",
                "Neurocomputer": "1",
                "AIPersonaCore": "1",
            },
            {
                ingredient.findtext("filter/thingDefs/li"): ingredient.findtext("count")
                for ingredient in ghost_recipe.findall(".//RecipeDef[defName='DMS_Make_Ghost']/ingredients/li")
            },
        )

        patch = ET.parse(ROOT / "Patches" / "EW_OccultechCompat.xml")
        ops = {op.findtext("xpath"): [li.text for li in op.findall("value/li")] for op in patch.findall("Operation")}
        self.assertIn(
            "DMS_EW_GhostProject",
            ops['Defs/ThingDef[defName="DMS_DataCache_Restricted"]/comps/li[@Class="Fortified.CompProperties_UseEffect_DiscoverResearch"]/researchProjects'],
        )
        self.assertEqual(
            ["DMS_EW_GhostProject", "DMS_EW_CooperativeIFF"],
            ops['Defs/ThingDef[defName="DMS_DataCache_Restricted"]/comps/li[@Class="Fortified.CompProperties_UseEffect_DiscoverResearch"]/researchProjects'],
        )
        self.assertEqual(
            ["DMS_EW_BioSignal"],
            ops['Defs/ThingDef[defName="DMS_DataCache_Sealed"]/comps/li[@Class="Fortified.CompProperties_UseEffect_DiscoverResearch"]/researchProjects'],
        )
        self.assertEqual(
            ["DMS_EW_GhostProject", "DMS_EW_CooperativeIFF", "DMS_EW_BioSignal"],
            ops['Defs/ThingDef[defName="DMS_ArchiveCasket"]/comps/li[@Class="DMS.CompProperties_UseEffect_UnsealArchive"]/researchProjects'],
        )

    def test_biosynthetic_brain_unlocks_from_brain_machine_tech(self):
        # 2026-12-04 用户定稿：脑机科技下的生物合成脑——继承 DMS 合成器官基类（自带仿生排异 giver），
        # 效率 150%、带宽 +20、意识 +50%、疼痛 -10%、休息下降 -50%、EBF 部件血量 10→20；
        # 机械打印机合成、挂 Brain 部位的安装/摘除手术对，及 FFF 图鉴页。
        root = ET.parse(ROOT / "Defs" / "ThingDefs_Misc" / "EW_BiosyntheticBrain.xml").getroot()

        hediff = root.find(".//HediffDef[defName='DMS_EW_BiosyntheticBrain']")
        self.assertEqual("DMS_SyntheticOrganHediffBase", hediff.get("ParentName"))
        self.assertEqual("1.5", hediff.findtext("addedPartProps/partEfficiency"))
        # solid:true（2026-12-07 用户定稿）＝真「替换」语义：物品卡显示「替代部位：大脑」，
        # 脑部走人工固体件伤害模型（不出血、无永久性脑损伤）——与仿生臂同款。
        self.assertEqual("true", hediff.findtext("addedPartProps/solid"))
        stage = hediff.find("stages/li")
        self.assertEqual("-0.1", stage.findtext("painOffset"))
        cons = stage.find("capMods/li[capacity='Consciousness']")
        self.assertEqual("0.5", cons.findtext("offset"))
        self.assertEqual("20", stage.findtext("statOffsets/MechBandwidth"))
        self.assertEqual("Ludeon.RimWorld.Biotech", stage.find("statOffsets/MechBandwidth").get("MayRequire"))
        self.assertEqual("-0.5", stage.findtext("statOffsets/RestFallRateFactor"))
        self.assertEqual("DMS_EW_BiosyntheticBrain", hediff.findtext("spawnThingOnRemoved"))
        self.assertEqual("1.0", hediff.findtext("comps/li[@Class='EBF.Hediffs.HediffCompProperties_MaxHPAdjust']/scaleAdjustment"))
        infos = [li.text for li in hediff.findall("modExtensions/li[@Class='Fortified.InfoDisplayExtension']/infos/li")]
        self.assertIn("DMS_Info_SyntheticRejection", infos)
        self.assertIn("DMS_EW_Info_BiosyntheticBrain", infos)

        item = root.find(".//ThingDef[defName='DMS_EW_BiosyntheticBrain']")
        self.assertEqual("DMS_SyntheticOrganBase", item.get("ParentName"))
        self.assertEqual(
            {
                "Neurocomputer": "2",
                "ComponentSpacer": "4",
                "Artifuscle": "20",
                "Plasfiber": "100",
                "Gold": "100",
                "Neutroamine": "50",
            },
            {child.tag: child.text for child in item.find("costList")},
        )
        self.assertEqual("DMS_EW_BioSignal", item.findtext("recipeMaker/researchPrerequisite"))

        install = root.find(".//RecipeDef[defName='InstallDMS_EW_BiosyntheticBrain']")
        self.assertEqual("SurgeryInstallBodyPartArtificialBase", install.get("ParentName"))
        self.assertEqual("Brain", install.findtext("appliedOnFixedBodyParts/li"))
        self.assertEqual("DMS_EW_BiosyntheticBrain", install.findtext("addsHediff"))
        remove = root.find(".//RecipeDef[defName='RemoveDMS_EW_BiosyntheticBrain']")
        self.assertEqual("SurgeryRemoveImplantBase", remove.get("ParentName"))
        self.assertEqual("DMS_EW_BiosyntheticBrain", remove.findtext("removesHediff"))
        self.assertIsNotNone(root.find(".//Fortified.FFF_InfoDef[defName='DMS_EW_Info_BiosyntheticBrain']"))

    def test_ghost_is_an_uncontrolled_overseer_with_twenty_bandwidth(self):
        # 2026-12-07 用户定稿：御械统一真 tracker 路线（FairyWing 领航员模式）——thingClass 保持
        # 基类 HumanlikeMech，tracker 由 Patch_LegacyGhostOverseerMechanitor 动态补挂、
        # 身份闸门由 Patch_EWMechanitorGate 放行；带宽 20、控制组 1 读自身 statBases。
        # OverseerSubject 从父类继承，不能重复挂载；2026-12-04 的
        # HumanlikeOverseerMech + CompOverseer dummy 方案已废弃，def 不得再残留其挂点。
        race = ET.parse(ROOT / "Defs" / "ThingDefs_Race" / "EW_Ghost.xml")
        thing = race.find(".//ThingDef[defName='DMS_Mech_Ghost']")
        self.assertEqual("Fortified.HumanlikeMech", thing.findtext("thingClass"))
        stats = {child.tag: child.text for child in thing.find("statBases")}
        self.assertEqual("20", stats.get("MechBandwidth"))
        self.assertEqual("1", stats.get("MechControlGroups"))
        comps = [li.get("Class") for li in thing.findall("comps/li")]
        self.assertNotIn("Fortified.CompProperties_Overseer", comps)
        self.assertNotIn("DMS.ElectronicWarfare.Comps.CompProperties_EWOverseerLegacyGizmos", comps)
        self.assertNotIn("Fortified.CompProperties_OverseerSubject", comps)
        self.assertNotIn("CompProperties_OverseerSubject", comps)

    def test_legacy_ghost_overseer_patches_guard_work_tab_and_assignment(self):
        # 2026-12-07 实机两修：① 工作页整页 NRE——PawnColumnWorker_Guest 直接读 pawn.guest.GetIcon()，
        # 机械体没有 guest 追踪器，前置守卫返回 null；② 幽灵指派不上机械体/划不了范围——
        # 原版指派入口全键定 pawn.mechanitor != null，照 FairyWing 给幽灵动态挂真 tracker。
        guard = (ROOT / "Source" / "DMS.ElectronicWarfare" / "Patches" / "Patch_EWGuestColumnNullGuard.cs").read_text(encoding="utf-8")
        self.assertIn("PawnColumnWorker_Guest", guard)
        self.assertIn("GetIconFor", guard)
        self.assertIn("GetIconTip", guard)

        tracker = (ROOT / "Source" / "DMS.ElectronicWarfare" / "Patches" / "Patch_LegacyGhostOverseerMechanitor.cs").read_text(encoding="utf-8")
        self.assertIn("PawnComponentsUtility.AddAndRemoveDynamicComponents", tracker)
        self.assertIn("new Pawn_MechanitorTracker(pawn)", tracker)
        # tracker 供所有基类幽灵（现行 def 与既有存档皆是）；relations 兜底：机械体默认无关系追踪器，
        # 而 Pawn_MechanitorTracker.OverseenPawns 直读 pawn.relations。
        self.assertIn('pawn.GetType() != typeof(HumanlikeMech)', tracker)
        self.assertIn("pawn.relations ??= new Pawn_RelationsTracker(pawn)", tracker)
        # 与 Patch_EWMechanitorGate 口径一致：非玩家阵营不补挂，未登场/未命名不提前调 Notify_PawnSpawned，
        # 避免触发 RM2 GestaltEngine.dll 对 pawn.Name.ToStringFull 的无判空解引用。
        self.assertIn("pawn.Faction == null || !pawn.Faction.IsPlayer", tracker)
        self.assertIn("pawn.Spawned && pawn.Name != null", tracker)
        # 废弃的 dummy 转发组件须已删除（统一路线后无转发对象）。
        self.assertFalse((ROOT / "Source" / "DMS.ElectronicWarfare" / "Comps" / "CompEWOverseerLegacyGizmos.cs").exists())

    def test_ghost_gets_allowed_area_cell_in_schedule_tab(self):
        # 2026-12-07 实机：管制页（Schedule/Restrict 表）幽灵行没有活动区——原版
        # PawnColumnWorker_AllowedArea.DoCell 对机械体要求 GetOverseer() != null，幽灵
        # 刻意不受控故整格留白。前置补丁按 defName 锁定幽灵、代画 AreaAllowedGUI 选择器。
        source = (ROOT / "Source" / "DMS.ElectronicWarfare" / "Patches" / "Patch_EWMechAllowedAreaColumn.cs").read_text(encoding="utf-8")
        self.assertIn("PawnColumnWorker_AllowedArea", source)
        self.assertIn('defName != "DMS_Mech_Ghost"', source)
        self.assertIn("DoAllowedAreaSelectors", source)
        # 只放行绘制，执行侧靠原版通用的 RespectsAllowedArea，不得自造执行逻辑。
        self.assertIn("SupportsAllowedAreas", source)

    def test_debug_action_exists_to_damage_brain_directly(self):
        # 2026-12-07：原版 DEV「造成伤害」即使指定大脑也会先结算在头壳上；测试用
        # 调试选项须绕过伤害结算、直接对大脑部件挂真实损伤（GetBrain + AddHediff）。
        source = (ROOT / "Source" / "DMS.ElectronicWarfare" / "DebugActions_EW.cs").read_text(encoding="utf-8")
        self.assertIn("DamageBrain", source)
        self.assertIn("GetBrain()", source)
        self.assertIn("HediffMaker.MakeHediff", source)
        self.assertIn("ToolMapForPawns", source)

    def test_biosynthetic_brain_hit_points_do_not_require_ebf(self):
        # 2026-12-07 用户定稿：20 耐久不应强制依赖 EBF。原版部件最大生命=hitPoints×HealthScale
        # （无任何 hediff 输入点，原版义体抬不了部件血量），未装 EBF 时 def 里的 MaxHPAdjust
        # comp 静默缺席，须由本模组补丁兜底 ×2；EBF 在位时让位防双重叠加。
        source = (ROOT / "Source" / "DMS.ElectronicWarfare" / "Patches" / "Patch_EWBiosyntheticBrainHitPoints.cs").read_text(encoding="utf-8")
        self.assertIn("BodyPartDef.GetMaxHealth", source)
        self.assertIn('defName == "DMS_EW_BiosyntheticBrain"', source)
        self.assertIn("__result *= 2f", source)
        self.assertIn('ModsConfig.IsActive("V1024.EBFramework")', source)

    def test_ghost_passes_mechanitor_gate_without_mechlink(self):
        # 2026-12-07 实机两连修：①幽灵无带宽面板/指派不上/骇不了休眠机兵——IsMechanitor 要求机械链路；
        # ②控制封存机兵时 NRE 风暴——原版在生命周期里摘除「不该是御械师」的 tracker（空 tracker 换血，
        # 控制组分配丢失而关系还在 → GetControlGroup null → ThinkNode/CanDraftMech 解引用炸）。
        # 根治=放行 ShouldBeMechanitor（全游戏仅 AARDC 创建/摘除 + IsMechanitor 三个消费点）：
        # 原版自己创建并永不摘除 tracker，IsMechanitor 自动为真。
        source = (ROOT / "Source" / "DMS.ElectronicWarfare" / "Patches" / "Patch_EWMechanitorGate.cs").read_text(encoding="utf-8")
        self.assertIn("MechanitorUtility.ShouldBeMechanitor", source)
        self.assertIn('defName == "DMS_Mech_Ghost"', source)
        self.assertIn("__result = true", source)
        # 御械师侧 Overseer 关系会让 GetOverseer(幽灵) 反解出它监管的机兵（无 mechanitor）→
        # CanDraftMech(幽灵) NRE。2026-12-13 晚用户定稿：幽灵作为机械体应可被控制——契约为
        # 过滤式：非御械师伙伴置空并重扫真御械师伙伴（控制/断开链完整，关系与控制组由原版
        # PawnRelationWorker_Overseer 自动维护）。2026-12-13 23:25 会话补强：当天反复控制/断开
        # 留下失同步陈旧关系（关系在、控制组没装人）——「真御械师」必须同时满足 IsMechanitor
        # 且 GetControlGroup(ghost) != null，否则原版 ThinkNode_ConditionalWorkMode.Satisfied 的
        # 裸解引用 NRE。被控幽灵的作业循环风险由 Patch_EWJobLoopGuard 断路，不在此扩大封锁面。
        uncontrolled = (ROOT / "Source" / "DMS.ElectronicWarfare" / "Patches" / "Patch_EWUncontrolledGhost.cs").read_text(encoding="utf-8")
        self.assertIn("MechanitorUtility.GetOverseer", uncontrolled)
        self.assertIn('pawn.def.defName != "DMS_Mech_Ghost"', uncontrolled)
        self.assertIn("MechanitorUtility.IsMechanitor(candidate)", uncontrolled)
        # Pathfinding also runs this check on worker threads. GetControlGroup rebuilds
        # the shared MechsForReading scratch list and cannot be used here.
        self.assertNotIn(".GetControlGroup(ghost)", uncontrolled)
        self.assertNotIn(".MechsForReading", uncontrolled)
        self.assertIn("ghost.IsGestating()", uncontrolled)
        self.assertIn("group.AssignedMechs", uncontrolled)
        self.assertIn("assigned.pawn == ghost", uncontrolled)
        self.assertIn("pawn.relations?.DirectRelations", uncontrolled)
        self.assertIn("PawnRelationDefOf.Overseer", uncontrolled)
        # The relation rescan predicate must reuse the same strict helper (no weaker duplicate).
        self.assertIn("HoldsGhostInControlGroup(relation.otherPawn, pawn)", uncontrolled)
        # 机械体殖民者 + 意识形态的组合会让 CertaintyChangeFactor 去机兵种族表里找
        # HumanlikeChild/Adult 而红字报错——前置对幽灵钉 1f（与退化曲线行为一致，仅消错）。
        certainty = (ROOT / "Source" / "DMS.ElectronicWarfare" / "Patches" / "Patch_EWGhostIdeoCertainty.cs").read_text(encoding="utf-8")
        self.assertIn("get_CertaintyChangeFactor", certainty)
        self.assertIn('defName != "DMS_Mech_Ghost"', certainty)
        self.assertIn("__result = 1f", certainty)
        # 幽灵须能做研究工作——Fortified 休眠机兵骇入选项的第一道门禁。
        ghost = ET.parse(ROOT / "Defs" / "ThingDefs_Race" / "EW_Ghost.xml")
        work_types = [li.text for li in ghost.findall(".//ThingDef[defName='DMS_Mech_Ghost']/race/mechEnabledWorkTypes/li")]
        self.assertIn("Research", work_types)

    def test_ghost_stays_awake_without_selection_or_changing_control(self):
        source = ROOT / "Source/DMS.ElectronicWarfare"
        agent = (source / "Comps/CompEWIndependentAgent.cs").read_text()
        spawn, gizmos = agent.split("public override IEnumerable<Gizmo> CompGetGizmosExtra()")
        self.assertNotIn("if (!respawningAfterLoad)", spawn)
        self.assertIn("SyncAwakening();", spawn)
        self.assertNotIn("SyncAwakening();", gizmos.split("internal void SyncAwakening")[0])
        self.assertIn("Scribe.mode == LoadSaveMode.PostLoadInit", agent)
        self.assertIn("dms.woken = true;", agent)
        self.assertIn("dms.woken_Lurk = false;", agent)
        self.assertIn("dms.outgoing = false;", agent)
        self.assertNotIn("dms.woken = pawn.GetOverseer()", agent)
        self.assertNotIn("dms.Wake(", agent)
        patch = (source / "Patches/Patch_EWUncontrolledGhost.cs").read_text()
        for target in ("CompDeadManSwitch", "CompOverseerSubject"):
            self.assertIn(f'PropertyGetter(typeof({target}),', patch)
        self.assertNotIn("RemoveDirectRelation(", agent)
        self.assertNotIn("AddDirectRelation(", agent)

    def test_ghost_excludes_random_departure_and_preserves_bandwidth(self):
        patch = self.source("Patches", "Patch_EWGhostAwakening.cs")
        self.assertIn('typeof(CompDeadManSwitch), "TryTriggerDMS"', patch)
        self.assertIn("typeof(GameComponent_DMS)", patch)
        self.assertIn("!CompEWIndependentAgent.IsPlayerGhost", patch)
        self.assertIn("predicate(", patch)
        self.assertIn('HarmonyAfter("Fortified")', patch)
        self.assertIn("OverseerSubjectState.RequiresBandwidth", patch)
        self.assertIn("nameof(MechanitorUtility.CanDraftMech)", patch)
        self.assertIn("MechControllerInsufficientBandwidth", patch)
        self.assertIn("ControlledPawns.Contains", patch)

    def test_ghost_tactical_synergy_has_six_five_day_stages(self):
        # 六阶段 × 每阶段 5 游戏日（征召 ×2）：第 k 阶阈值 (k-1)/6，全程 30 日。
        # comp 的进度除数必须是 stageCount（旧版硬编码 4 且阈值按 1/3 间隔，实际每阶 6.7 日与设计不符）。
        hediffs = ET.parse(ROOT / "Defs" / "HediffDefs" / "EW_GhostHediffs.xml")
        synergy = hediffs.find(".//HediffDef[defName='DMS_EW_H_TacticalSynergy']")
        stages = synergy.findall("stages/li")
        self.assertEqual(6, len(stages))
        self.assertEqual(
            ["0.167", "0.333", "0.5", "0.667", "0.833"],
            [s.findtext("minSeverity") for s in stages[1:]],
        )
        final = stages[5]
        self.assertEqual("10", final.findtext("statOffsets/ShootingAccuracyPawn"))
        self.assertEqual("10", final.findtext("statOffsets/MeleeHitChance"))
        self.assertEqual("2.0", final.findtext("statOffsets/HackingSpeed"))
        # Hacking is a Core feature in 1.7 (stat, job and work giver live in Data/Core, and StatDefOf.HackingSpeed
        # carries no DLC attribute), so gating the bonus on Ideology would drop it for players without that DLC.
        self.assertEqual(
            ["0.5", "0.7", "1.0", "1.2", "1.5", "2.0"],
            [s.findtext("statOffsets/HackingSpeed") for s in stages],
        )
        for stage in stages:
            self.assertIsNone(stage.find("statOffsets/HackingSpeed").get("MayRequire"))
        self.assertEqual("Ludeon.Rimworld.Biotech", final.find("statOffsets/BandwidthCost").get("MayRequire"))
        self.assertEqual("-1", final.findtext("statOffsets/BandwidthCost"))
        self.assertEqual("0.5", final.findtext("statFactors/AimingDelayFactor"))
        self.assertEqual("0.3", final.findtext("statFactors/StaggerDurationFactor"))
        self.assertEqual("0.50", final.findtext("capMods/li[capacity='Moving']/offset"))
        self.assertEqual("0.50", final.findtext("capMods/li[capacity='Consciousness']/offset"))
        # The incoming damage bonus was dropped (2026-11-28). From the second stage on, each stage cuts
        # the energy usage factor by a further 10% and the repair energy cost by a further 20%, both as
        # linear statFactors: the final stage halves energy use and makes repairs free of energy.
        for stage in stages:
            self.assertIsNone(stage.find("statOffsets/IncomingDamageFactor"))
            self.assertIsNone(stage.find("statFactors/IncomingDamageFactor"))
        for stat in ("MechEnergyUsageFactor", "MechEnergyLossPerHP"):
            self.assertIsNone(stages[0].find(f"statFactors/{stat}"))
        self.assertEqual(
            ["0.9", "0.8", "0.7", "0.6", "0.5"],
            [s.findtext("statFactors/MechEnergyUsageFactor") for s in stages[1:]],
        )
        self.assertEqual(
            ["0.8", "0.6", "0.4", "0.2", "0"],
            [s.findtext("statFactors/MechEnergyLossPerHP") for s in stages[1:]],
        )

        ghost = ET.parse(ROOT / "Defs" / "ThingDefs_Race" / "EW_Ghost.xml")
        comp = ghost.find(".//li[@Class='DMS.ElectronicWarfare.Comps.CompProperties_EWTacticalSynergy']")
        self.assertEqual("300000", comp.findtext("ticksPerStage"))
        self.assertEqual("6", comp.findtext("stageCount"))

        source = (
            ROOT / "Source" / "DMS.ElectronicWarfare" / "Comps" / "CompEWTacticalSynergy.cs"
        ).read_text()
        self.assertIn("Props.ticksPerStage * Props.stageCount", source)
        self.assertNotIn("* 4f", source)

        zh = ET.parse(
            ROOT / "Languages" / "ChineseSimplified" / "DefInjected" / "HediffDef" / "EW_Hediffs.xml"
        )
        self.assertEqual(
            ["初识", "适应", "优化", "熟练", "精通", "极致"],
            [
                zh.findtext(f"DMS_EW_H_TacticalSynergy.stages.{i}.label")
                for i in range(6)
            ],
        )

    def test_drone_beacons_use_12_cell_aura_and_relocation_contract(self):
        beacons = ET.parse(ROOT / "Defs" / "ThingDefs_Misc" / "EW_DroneBeacons.xml")
        expected_radii = {
            "DMS_EW_Beacon_ElectroFear": 7.0,
            "DMS_EW_Beacon_Decoy": 15.0,
        }
        for beacon in beacons.findall("ThingDef[@ParentName='DMS_EW_BeaconBase']"):
            def_name = beacon.findtext("defName")
            comp = beacon.find("comps/li")
            self.assertEqual(expected_radii.get(def_name, 12.0), float(comp.findtext("radius")), def_name)
            self.assertEqual(25.0, float(comp.findtext("relocateRange")), def_name)
            self.assertEqual(600, int(comp.findtext("relocateCooldownTicks")), def_name)

        auras = ET.parse(ROOT / "Defs" / "HediffDefs" / "EW_AuraEffects.xml")
        for hediff in auras.findall("HediffDef"):
            self.assertEqual(12.0, float(hediff.findtext("comps/li/radius")))

        beacon_src = (
            ROOT / "Source" / "DMS.ElectronicWarfare" / "Comps" / "CompEWDroneBeacon.cs"
        ).read_text()
        self.assertIn("CompGetGizmosExtra()", beacon_src)
        self.assertIn("BeginRelocateTargeting", beacon_src)
        self.assertIn("LaunchRelocate", beacon_src)
        self.assertIn("relocateCooldownRemaining", beacon_src)

        flyer_src = (
            ROOT / "Source" / "DMS.ElectronicWarfare" / "Flight" / "EWDroneFlyer.cs"
        ).read_text()
        self.assertIn("carriedAgeTicks++", flyer_src)
        self.assertIn("RestoreRelocatedState", flyer_src)

    def test_aura_belts_merged_and_buffs_only_key_on_friendlies(self):
        # 2026-11-29: optic-lock folded into fire-control and photonic-blind into
        # jamming - one buff drone and one fire-suppression drone, 7 belts down to 5.
        # Buff auras also stopped sharing the debuff research gates: they key on
        # friendly transponders instead, so friendlies (mech or organic) always
        # qualify and enemies never do - previously enemy mechanoids got the buff
        # while human colonists did not, because the mech-only + pre-IFF gates ran
        # on both aura kinds.
        belts = ET.parse(ROOT / "Defs" / "ThingDefs_Apparel" / "EW_DroneBelts.xml")
        self.assertEqual(
            {
                "DMS_EW_Belt_FireControl",
                "DMS_EW_Belt_Jamming",
                "DMS_EW_Belt_ServoLock",
                "DMS_EW_Belt_ElectroFear",
                "DMS_EW_Belt_Decoy",
            },
            {b.findtext("defName") for b in belts.findall("ThingDef[@ParentName='DMS_EW_BeltBase']")},
        )
        beacons = ET.parse(ROOT / "Defs" / "ThingDefs_Misc" / "EW_DroneBeacons.xml")
        self.assertEqual(
            {
                "DMS_EW_Beacon_FireControl",
                "DMS_EW_Beacon_Jamming",
                "DMS_EW_Beacon_ServoLock",
                "DMS_EW_Beacon_ElectroFear",
                "DMS_EW_Beacon_Decoy",
            },
            {b.findtext("defName") for b in beacons.findall("ThingDef[@ParentName='DMS_EW_BeaconBase']")},
        )

        # Merged aura numbers: fire-control carries the old optic-lock accuracy
        # bonus, jamming the old photonic-blind accuracy penalty.
        auras = ET.parse(ROOT / "Defs" / "HediffDefs" / "EW_AuraEffects.xml")
        fire = auras.find("HediffDef[defName='DMS_EW_H_FireControl']/stages/li")
        self.assertEqual("0.7", fire.findtext("statFactors/AimingDelayFactor"))
        self.assertEqual("0.75", fire.findtext("statFactors/RangedCooldownFactor"))
        self.assertEqual("3", fire.findtext("statOffsets/ShootingAccuracyPawn"))
        jam = auras.find("HediffDef[defName='DMS_EW_H_Jamming']/stages/li")
        self.assertEqual("1.5", jam.findtext("statFactors/AimingDelayFactor"))
        self.assertEqual("1.5", jam.findtext("statFactors/RangedCooldownFactor"))
        self.assertEqual("-5", jam.findtext("statOffsets/ShootingAccuracyPawn"))

        # Eligibility: the organic (Bio-Signal) gate runs for every target mode - without
        # that research even buffs only reach mechanoid friendlies (2026-11-29 second
        # correction: they had briefly hit organic friendlies too). The friend-or-foe
        # rule itself is a three-way switch (2026-12-08): FriendliesOnly (fire-control
        # datalink keys on faction alone), HostilesOnly (decoys are hostile-only from
        # day one, never depending on Cooperative IFF) and EvolvesWithIFF (indiscriminate
        # until the IFF research, hostile-only after). The mode is derived from the
        # def's isBuff/isDecoy booleans, which still drive bar colour and taunt behaviour.
        src = (
            ROOT / "Source" / "DMS.ElectronicWarfare" / "Comps" / "CompEWDroneBeacon.cs"
        ).read_text()
        method = src[src.index("public static bool IsEligibleForBeacon"):]
        self.assertIn('if (!isMech && !ResearchDone("DMS_EW_BioSignal"))', method)
        self.assertIn("case EWBeaconTargetMode.FriendliesOnly:", method)
        self.assertIn("case EWBeaconTargetMode.HostilesOnly:", method)
        self.assertIn("faction == null || pawn.Faction == faction", method)
        self.assertIn("return faction != null && pawn.HostileTo(faction);", method)
        self.assertIn('ResearchDone("DMS_EW_CooperativeIFF")', method)
        # The organic gate runs for every mode, so it must precede the switch entirely.
        self.assertLess(
            method.index('ResearchDone("DMS_EW_BioSignal")'),
            method.index("case EWBeaconTargetMode.FriendliesOnly:"),
        )
        # Mode derivation: decoy wins over buff (a decoy is never a buff beacon).
        self.assertIn("Props.isDecoy ? EWBeaconTargetMode.HostilesOnly", src)
        self.assertIn("Props.isBuff ? EWBeaconTargetMode.FriendliesOnly", src)
        # The fear pulse in the flight flyer goes through the research-evolved branch.
        flyer = (ROOT / "Source" / "DMS.ElectronicWarfare" / "Flight" / "EWDroneFlyer.cs").read_text()
        self.assertIn(
            "IsEligibleForBeacon(pawn, casterFaction, EWBeaconTargetMode.EvolvesWithIFF)", flyer
        )

    def test_fire_control_belt_unlocks_with_cooperative_iff(self):
        # 2026-11-29 follow-up: the fire-control belt moved from Tactical Drone Basics to
        # Cooperative IFF - its buff datalink keys on friendly transponders, so the belt
        # arrives together with the transponder tech. Jamming and servo-lock keep
        # inheriting the Basis prerequisite from the belt base. 2026-12-08: the decoy
        # belt joined it - its taunt is hostile-only from day one (no pre-IFF
        # indiscriminate phase), so it is also unlocked by the identification tech.
        belts = ET.parse(ROOT / "Defs" / "ThingDefs_Apparel" / "EW_DroneBelts.xml")
        fire = belts.find("ThingDef[defName='DMS_EW_Belt_FireControl']")
        self.assertEqual(
            "DMS_EW_CooperativeIFF",
            fire.findtext("recipeMaker/researchPrerequisite"),
        )
        decoy = belts.find("ThingDef[defName='DMS_EW_Belt_Decoy']")
        self.assertEqual(
            "DMS_EW_CooperativeIFF",
            decoy.findtext("recipeMaker/researchPrerequisite"),
        )
        for still_basic in ("DMS_EW_Belt_Jamming", "DMS_EW_Belt_ServoLock"):
            belt = belts.find(f"ThingDef[defName='{still_basic}']")
            self.assertIsNone(belt.find("recipeMaker"), still_basic)

        research = ET.parse(ROOT / "Defs" / "ResearchProjectDefs" / "EW_Research.xml")
        iff = research.find("ResearchProjectDef[defName='DMS_EW_CooperativeIFF']")
        for unlocked in ("DMS_EW_Belt_FireControl", "DMS_EW_Belt_Decoy"):
            self.assertIn(
                unlocked,
                [li.text for li in iff.findall("descriptionHyperlinks/ThingDef")],
            )

    def test_advanced_ew_additions_contracts(self):
        # Electro-Fear belt unlocked by DMS_EW_AdvancedLances (the decoy belt moved to
        # Cooperative IFF on 2026-12-08 - see test_fire_control_belt_unlocks_with_cooperative_iff).
        belts = ET.parse(ROOT / "Defs" / "ThingDefs_Apparel" / "EW_DroneBelts.xml")
        for belt_name, beacon_name in (
            ("DMS_EW_Belt_ElectroFear", "DMS_EW_Beacon_ElectroFear"),
        ):
            belt = belts.find(f"ThingDef[defName='{belt_name}']")
            self.assertIsNotNone(belt, belt_name)
            self.assertEqual("DMS_EW_AdvancedLances", belt.findtext("recipeMaker/researchPrerequisite"))
            self.assertEqual(beacon_name, belt.findtext("comps/li/beaconDef"))

        # Electro-Fear pulse beacon: radius 7, detonateOnArrival, 600 ticks (10s, raised
        # from 3s on 2026-11-29), EMP visual DamageDef
        beacons = ET.parse(ROOT / "Defs/ThingDefs_Misc/EW_DroneBeacons.xml")
        fear_beacon = beacons.find("ThingDef[defName='DMS_EW_Beacon_ElectroFear']/comps/li")
        self.assertEqual("true", fear_beacon.findtext("detonateOnArrival"))
        self.assertEqual(7.0, float(fear_beacon.findtext("radius")))
        self.assertEqual(600, int(fear_beacon.findtext("fearDurationTicks")))
        self.assertEqual("DMS_EW_ElectroFearPulse", fear_beacon.findtext("pulseDamageDef"))

        # The fear hediff's own default and the mental state's fallback recovery window
        # must both track the 600-tick duration.
        fear_hediff = ET.parse(ROOT / "Defs/HediffDefs/EW_LanceEffects.xml").find(
            "HediffDef[defName='DMS_EW_H_ElectroFear']"
        )
        self.assertEqual(600, int(fear_hediff.findtext("comps/li/disappearsAfterTicks")))
        fear_state = ET.parse(ROOT / "Defs/Misc/EW_ElectroFearDefs.xml").find(
            "MentalStateDef[defName='DMS_EW_ElectroFear']"
        )
        self.assertEqual(600, int(fear_state.findtext("minTicksBeforeRecovery")))
        self.assertGreater(int(fear_state.findtext("maxTicksBeforeRecovery")), 600)

        # 2026-11-29: the two one-shot lances moved to the right-hand group so a belt-layer
        # loadout works (drone belt on Waist, wristband on LeftHand, lance on RightHand).
        # XML inheritance appends list entries, so the overrides need Inherit="False" to
        # actually replace the base's Waist; ranged lances inherit Waist.
        lance_defs = ET.parse(ROOT / "Defs/ThingDefs_Apparel/EW_Lances.xml")
        for one_shot in ("DMS_EW_Lance_ServoFuser", "DMS_EW_Lance_ProtocolOverrider"):
            item = lance_defs.find(f"ThingDef[defName='{one_shot}']")
            groups = item.find("apparel/bodyPartGroups")
            self.assertEqual(["RightHand"], [li.text for li in groups.findall("li")], one_shot)
            self.assertEqual("False", groups.get("Inherit"), one_shot)
            self.assertIsNone(item.find("apparel/wornGraphicPath"), one_shot)
        self.assertEqual(
            "Waist",
            lance_defs.find("ThingDef[@Name='DMS_EW_LanceBase']/apparel/bodyPartGroups/li").text,
        )
        for ranged_lance in ("DMS_EW_Lance_OpticMarker", "DMS_EW_Lance_TurretHijacker"):
            self.assertIsNone(
                lance_defs.find(f"ThingDef[defName='{ranged_lance}']/apparel/bodyPartGroups")
            )

        # Decoy beacon: EWDecoyBeacon, radius 15, isDecoy, allowRangedDamage
        decoy_beacon = beacons.find("ThingDef[defName='DMS_EW_Beacon_Decoy']")
        self.assertEqual("DMS.ElectronicWarfare.Comps.EWDecoyBeacon", decoy_beacon.findtext("thingClass"))
        self.assertEqual("true", decoy_beacon.findtext("comps/li/isDecoy"))
        self.assertEqual("true", decoy_beacon.findtext("comps/li/allowRangedDamage"))
        self.assertEqual(15.0, float(decoy_beacon.findtext("comps/li/radius")))

        # Optic Weakness Marker Gun: range 50, LOS required, side-only worn graphic,
        # 60s hediff with remaining time + +50% additive incoming damage offset
        lances = ET.parse(ROOT / "Defs" / "ThingDefs_Apparel" / "EW_Lances.xml")
        marker = lances.find("ThingDef[defName='DMS_EW_Lance_OpticMarker']")
        self.assertIsNotNone(marker)
        self.assertEqual(50.0, float(marker.findtext("verbs/li/range")))
        self.assertEqual("true", marker.findtext("verbs/li/requireLineOfSight"))
        self.assertEqual("Things/Apparel/EW_Lance/Lance_OpticMarker_Worn", marker.findtext("apparel/wornGraphicPath"))
        self.assertEqual("(0,0)", marker.findtext("apparel/wornGraphicData/north/scale"))
        self.assertEqual("(0,0)", marker.findtext("apparel/wornGraphicData/south/scale"))

        hediffs = ET.parse(ROOT / "Defs" / "HediffDefs" / "EW_LanceEffects.xml")
        mark_hediff = hediffs.find("HediffDef[defName='DMS_EW_H_OpticWeaknessMark']")
        self.assertIsNotNone(mark_hediff)
        self.assertEqual(3600, int(mark_hediff.findtext("comps/li/disappearsAfterTicks")))
        self.assertEqual("true", mark_hediff.findtext("comps/li/showRemainingTime"))
        self.assertEqual(0.5, float(mark_hediff.findtext("stages/li/statOffsets/IncomingDamageFactor")))
        self.assertIsNone(mark_hediff.find("stages/li/statFactors/IncomingDamageFactor"))

        # ThinkTree patch for Mechanoid Electro-Fear
        think_patch = (ROOT / "Patches" / "EW_ElectroFearThinkTree.xml").read_text()
        self.assertIn("DMS_EW_ElectroFear", think_patch)
        self.assertIn("JobGiver_FleeAllPawns", think_patch)

        # Vanilla keeps PanicFlee in MentalStateNonCritical; MentalStateCritical only holds the berserk
        # states. An Insert anchored at a PanicFlee branch there matched nothing and failed at load
        # (2026-11-27 in-game log). Humanlikes/animals share the NonCritical subtree, while DMS units
        # use their own think trees and need a branch each.
        operations = [op for op in ET.parse(ROOT / "Patches" / "EW_ElectroFearThinkTree.xml").getroot() if isinstance(op.tag, str)]
        self.assertEqual(
            {
                "Mechanoid": "PatchOperationInsert",
                "MentalStateNonCritical": "PatchOperationAdd",
                "Animal": "PatchOperationInsert",
                "DMS_Mechanoid": "PatchOperationInsert",
                "DMS_HumanlikeMech": "PatchOperationInsert",
                "DMS_AMO": "PatchOperationInsert",
            },
            {op.findtext("xpath").split('defName="')[1].split('"')[0]: op.get("Class") for op in operations},
        )
        self.assertNotIn('defName="MentalStateCritical"]', think_patch)
        for op in operations:
            self.assertEqual("ThinkNode_ConditionalMentalState", op.find("value/li").get("Class"))
            self.assertEqual("DMS_EW_ElectroFear", op.findtext("value/li/state"))
            self.assertIn("JobGiver_FleeAllPawns", [li.get("Class") for li in op.findall("value//li")])

    def test_awakened_ghost_can_receive_orders_on_its_own_map_across_maps(self):
        patch = self.source("Patches", "Patch_InMechanitorCommandRange_MechSyncRelay.cs")
        self.assertIn("nameof(MechanitorUtility.InMechanitorCommandRange)", patch)
        self.assertIn("mech.Faction != Faction.OfPlayer", patch)
        self.assertIn("mech.GetOverseer()", patch)
        self.assertIn("CompEWIndependentAgent.IsPlayerGhost(mech)", patch)
        self.assertIn('HarmonyAfter("Fortified")', patch)
        self.assertNotIn("overseer.MapHeld == map", patch)
        self.assertIn("HasInsufficientBandwidth(mech)", patch)
        self.assertIn("target.Cell.InBounds(map)", patch)
        self.assertIn("target.Thing.MapHeld == map", patch)
        self.assertNotIn(".woken", patch)
        self.assertNotIn("SyncAwakening(", patch)

    def test_mech_sync_wristband_is_a_wearable_control_relay(self):
        # 2026-12-19 fix: replaced Fortified.CompProperties_SubRelay (which removed dropped
        # apparel from allSubRelays and never re-added it on equip, while skipping same-map
        # checks for worn apparel) with our stateless CompEWMechSyncRelay + Harmony postfix.
        item = ET.parse(ROOT / "Defs" / "ThingDefs_Apparel" / "EW_MechSyncWristband.xml").find("ThingDef")
        self.assertEqual("DMS_EW_Apparel_MechSyncWristband", item.findtext("defName"))
        self.assertIsNone(item.find("comps/li[@Class='Fortified.CompProperties_SubRelay']"))
        relay = item.find("comps/li[@Class='DMS.ElectronicWarfare.Comps.CompProperties_EWMechSyncRelay']")
        self.assertIsNotNone(relay)
        self.assertEqual(25.0, float(relay.findtext("relayRange")))

        comp_src = self.source("Comps", "CompEWMechSyncRelay.cs")
        for needle in ("PawnsInFaction(Faction.OfPlayer)", "WornByCorpse", "MapHeld != map", "CompDrawWornExtras", "GenDraw.DrawRadiusRing"):
            self.assertIn(needle, comp_src)

        patch_src = self.source("Patches", "Patch_InMechanitorCommandRange_MechSyncRelay.cs")
        self.assertIn(
            "[HarmonyPatch(typeof(MechanitorUtility), nameof(MechanitorUtility.InMechanitorCommandRange))]",
            patch_src,
        )
        self.assertIn("CompEWMechSyncRelay.IsCoveredByAnyWearer", patch_src)
        # Belt (the vanilla "accessory" layer) on the left hand only (2026-11-29: moved off the
        # right hand for the one-shot lances), so it stacks with a drone belt and a lance.
        self.assertEqual(["Belt"], [li.text for li in item.findall("apparel/layers/li")])
        self.assertEqual(["LeftHand"], [li.text for li in item.findall("apparel/bodyPartGroups/li")])

        self.assertEqual("DMS_EW_AdvancedLances", item.findtext("recipeMaker/researchPrerequisite"))
        self.assertEqual(["FabricationBench"], [li.text for li in item.findall("recipeMaker/recipeUsers/li")])
        self.assertEqual(
            {"Plasteel": "30", "ComponentSpacer": "1"},
            {child.tag: child.text for child in item.find("costList")},
        )

        research = ET.parse(ROOT / "Defs" / "ResearchProjectDefs" / "EW_Research.xml")
        unlocked = research.findall(".//ResearchProjectDef[defName='DMS_EW_AdvancedLances']/descriptionHyperlinks/*")
        self.assertIn("DMS_EW_Apparel_MechSyncWristband", [li.text for li in unlocked])

        # By design the wristband is never drawn on the wearer. An empty worn path makes
        # ApparelGraphicRecordGetter.TryGetGraphicApparel return false, so the engine creates no
        # render node (vanilla Apparel_Pants / Apparel_ShieldBelt work the same way).
        self.assertIsNone(item.find("apparel/wornGraphicPath"))
        self.assertIsNone(item.find("apparel/wornGraphicData"))
        self.assertTrue((ROOT / "Textures" / (item.findtext("graphicData/texPath") + ".png")).is_file())

        zh = ET.parse(ROOT / "Languages" / "ChineseSimplified" / "DefInjected" / "ThingDef" / "EW_Apparel.xml")
        self.assertEqual("机械指挥同步手环", zh.findtext("DMS_EW_Apparel_MechSyncWristband.label"))

    def test_ghost_can_form_caravans_as_an_independent_agent(self):
        # Fortified.HumanlikeMech implements ICaravanOwner but CanCaravan is false; every caravan-related
        # pass in Fortified (dialog check, item reachability, gathering duties, leaving the map edge,
        # reform, settling) is keyed on that flag, so the Ghost only needs it flipped for itself.
        ghost = ET.parse(ROOT / "Defs" / "ThingDefs_Race" / "EW_Ghost.xml").find("ThingDef[defName='DMS_Mech_Ghost']")
        # The patch targets the base getter: another thingClass would bypass it, and saves restore pawns
        # by their saved class name anyway. 2026-12-07 用户定稿统一真 tracker 路线，thingClass 即基类
        # HumanlikeMech 本身，远行队 getter 补丁直接命中。
        self.assertEqual("Fortified.HumanlikeMech", ghost.findtext("thingClass"))
        agent = ghost.find("comps/li[@Class='DMS.ElectronicWarfare.Comps.CompProperties_EWIndependentAgent']")
        self.assertIsNotNone(agent)
        self.assertEqual("true", agent.findtext("canFormCaravan"))
        self.assertIn("ITab_Pawn_FormingCaravan", [li.text for li in ghost.findall("inspectorTabs/li")])

        patches = ROOT / "Source" / "DMS.ElectronicWarfare" / "Patches"
        patch = (patches / "Patch_IndependentAgentCanFormCaravan.cs").read_text()
        self.assertIn("nameof(Fortified.HumanlikeMech.CanCaravan), MethodType.Getter", patch)
        self.assertIn("comp.Props.canFormCaravan", patch)

        comp = (ROOT / "Source" / "DMS.ElectronicWarfare" / "Comps" / "CompEWIndependentAgent.cs").read_text()
        self.assertIn("public bool canFormCaravan;", comp)

    def test_ghost_can_pilot_gravship_and_shuttle_as_an_independent_agent(self):
        # Vanilla hides building-provided right-click options from every mechanoid
        # (FloatMenuOptionProvider.MechanoidCanDo defaults to false and the FromThing provider does not
        # override it), which is where the shuttle's "enter" and the pilot console's launch option live;
        # CompShuttle.HasPilot only accepts free colonists (humanlike). Since 2026-12-03 the menu side is
        # opened wholesale by the single-gate patch (Patch_FloatMenu_SelectedPawnValid) - the old
        # forwarding provider merely duplicated those same vanilla options and was deleted. What stays
        # ours: the pilot eligibility patch and the spawn-time ideology fallback.
        ghost = ET.parse(ROOT / "Defs" / "ThingDefs_Race" / "EW_Ghost.xml").find("ThingDef[defName='DMS_Mech_Ghost']")
        agent = ghost.find("comps/li[@Class='DMS.ElectronicWarfare.Comps.CompProperties_EWIndependentAgent']")
        self.assertEqual("true", agent.findtext("canPilotShuttle"))
        # canLaunchGravship died with the forwarding provider (the gate patch opens the console option
        # for every parity pawn regardless); the def must not keep dead config around.
        self.assertIsNone(agent.find("canLaunchGravship"))

        source = ROOT / "Source" / "DMS.ElectronicWarfare"
        patch = (source / "Patches" / "Patch_IndependentAgentShuttlePilot.cs").read_text()
        self.assertIn("nameof(CompShuttle.HasPilot), MethodType.Getter", patch)
        self.assertIn("Props.canPilotShuttle", patch)
        self.assertIn("StatDefOf.PilotingAbility.Worker.IsDisabledFor(pawn)", patch)

        comp = (source / "Comps" / "CompEWIndependentAgent.cs").read_text()
        self.assertIn("pawn.ideo.SetIdeo(primary);", comp)
        # The vanilla pilot job reads the launch ritual off the operator's ideology; mechs have none.
        # The deleted provider patched this lazily on right-click; now it happens on spawn, player
        # faction only, inside PostSpawnSetup.
        self.assertIn("if ((parent as Pawn)?.Faction == Faction.OfPlayer)", comp)

    def test_no_forwarding_float_menu_providers(self):
        # 2026-12-03: the single gate (Patch_FloatMenu_SelectedPawnValid replacing get_IsMechanoid with
        # ShouldBlockMechMenu) opens every colonist float-menu provider for parity pawns. Custom
        # providers that merely forwarded vanilla options (Vehicle / Boarding / Carrying, deleted this
        # day) then duplicated every entry in the right-click menu. Menus/ may only hold providers with
        # genuinely custom behavior (ghost hack, drone belt reload).
        menus = ROOT / "Source" / "DMS.ElectronicWarfare" / "Menus"
        self.assertEqual(
            {"FloatMenuOptionProvider_EWGhostHack.cs", "FloatMenuOptionProvider_EWDroneBeltReload.cs"},
            {p.name for p in menus.glob("*.cs")},
        )
        gate = (ROOT / "Source" / "DMS.ElectronicWarfare" / "Patches" / "Patch_FloatMenu_SelectedPawnValid.cs").read_text()
        self.assertIn("ShouldBlockMechMenu", gate)

    def test_ghost_counts_as_an_able_colonist_for_transport_arrival(self):
        # Vanilla gates the site / settlement-attack / orbit arrival options on
        # TransportersArrivalActionUtility.AnyNonDownedColonist, which only counts IsColonist pawns. With just the
        # Ghost aboard every option vanished and CompLaunchable.ChoseWorldTarget launched with a null arrival action.
        ghost = ET.parse(ROOT / "Defs" / "ThingDefs_Race" / "EW_Ghost.xml").find("ThingDef[defName='DMS_Mech_Ghost']")
        agent = ghost.find("comps/li[@Class='DMS.ElectronicWarfare.Comps.CompProperties_EWIndependentAgent']")
        self.assertEqual("true", agent.findtext("canAssaultByTransporter"))

        source = ROOT / "Source" / "DMS.ElectronicWarfare"
        comp = (source / "Comps" / "CompEWIndependentAgent.cs").read_text()
        self.assertIn("public bool canAssaultByTransporter;", comp)

        patch = (source / "Patches" / "Patch_IndependentAgentTransportArrival.cs").read_text()
        self.assertIn("nameof(TransportersArrivalActionUtility.AnyNonDownedColonist)", patch)
        self.assertIn("public static void Postfix(", patch)
        self.assertIn("ref bool __result", patch)
        self.assertIn("__result = true;", patch)
        # Downed pawns must not count, same as vanilla.
        self.assertIn("!pawn.Downed &&", patch)
        self.assertIn("Props.canAssaultByTransporter == true", patch)

    def test_ghost_gets_a_relations_tracker_for_fortified_wake(self):
        # Fortified.CompDeadManSwitch.Wake() dereferences pawn.relations, which vanilla only creates for flesh pawns
        # and for mechs currently overseen by a player mechanitor; the Ghost normally has none (DEV "awaken" NRE).
        comp = (ROOT / "Source" / "DMS.ElectronicWarfare" / "Comps" / "CompEWIndependentAgent.cs").read_text()
        self.assertIn("EnsureRelations();", comp)
        self.assertRegex(
            comp,
            r"if \(pawn != null && pawn\.relations == null\)\s*\{\s*pawn\.relations = new Pawn_RelationsTracker\(pawn\);",
        )

    def test_ghost_work_types_all(self):
        # Fortified's HumanlikeMechUtility.ApplyWorkTypeRestrictions zeroes every work type that is not listed in
        # race.mechEnabledWorkTypes, so a work type the Ghost should do has to be listed explicitly.
        # 2026-12-01: the author asked for omnicompetent work (colonist-parity request)——full core list
        # plus DLC-conditional DarkStudy/Fishing, replacing the earlier 7-type list.
        ghost = ET.parse(ROOT / "Defs" / "ThingDefs_Race" / "EW_Ghost.xml").find("ThingDef[defName='DMS_Mech_Ghost']")
        self.assertEqual(
            ["Firefighter", "Patient", "Doctor", "PatientBedRest", "BasicWorker", "Warden", "Handling",
             "Cooking", "Hunting", "Construction", "Growing", "Mining", "PlantCutting", "Smithing",
             "Tailoring", "Art", "Crafting", "Hauling", "Cleaning", "Research", "Childcare",
             "DarkStudy", "Fishing"],
            [li.text for li in ghost.findall("race/mechEnabledWorkTypes/li")],
        )
        # 全局工作速度 150%（2026-12-03 用户定稿）——全能工作配 1.5 倍基础效率。
        self.assertEqual("1.5", ghost.findtext("statBases/WorkSpeedGlobal"))
        # DLC 条目必须带 MayRequire，无 DLC 环境不炸载入。
        dlc_entries = {li.text: li.get("MayRequire") for li in ghost.findall("race/mechEnabledWorkTypes/li[@MayRequire]")}
        self.assertEqual({"DarkStudy": "Ludeon.RimWorld.Anomaly", "Fishing": "Ludeon.RimWorld.Odyssey"}, dlc_entries)

    def test_ghost_colonist_parity_markers(self):
        # 2026-12-01 colonist parity: XML side of the contract——Character/Social tabs registered,
        # the CompProperties_EWColonistParity marker comp, and fixedGender=Female so vanilla
        # orientation rules (male-straight/lesbian may romance, female-straight may not) hold.
        root = ET.parse(ROOT / "Defs" / "ThingDefs_Race" / "EW_Ghost.xml").getroot()
        thing = root.find("ThingDef[defName='DMS_Mech_Ghost']")
        tabs = [li.text for li in thing.findall("inspectorTabs/li")]
        self.assertIn("ITab_Pawn_Character", tabs)
        self.assertIn("ITab_Pawn_Social", tabs)
        # 页签顺序（2026-12-07 修正）：检查面板按列表逆序渲染（InspectPaneUtility 逐个 curTabX -= 72，
        # 首项在最右），视觉与殖民者一致 = 列表照抄原版 BasePawn 顺序（可见项）：
        # 健康、需求、角色、社交、组建远行队、装备、记录。
        self.assertEqual(
            [
                "ITab_Pawn_Health",
                "ITab_Pawn_Needs",
                "ITab_Pawn_Character",
                "ITab_Pawn_Social",
                "ITab_Pawn_FormingCaravan",
                "ITab_Pawn_Gear",
                "ITab_Pawn_Log",
            ],
            tabs,
        )
        comps = [li.get("Class") for li in thing.findall("comps/li")]
        self.assertIn("DMS.ElectronicWarfare.Colonist.CompProperties_EWColonistParity", comps)
        self.assertEqual("Female", root.find("PawnKindDef[defName='DMS_Mech_Ghost']/fixedGender").text)

    def test_mod_entry_patches_class_by_class(self):
        # 2026-12-01 实机事故：整包 harmony.PatchAll(assembly) 是原子的——一个补丁类标到不存在的签名
        # （HarmonyException: Undefined target method）就让 Mod 构造函数抛异常，本模组**全部**补丁
        # （含早已实机验证过的旧补丁）一个都打不上，游戏内表现为"什么功能都没有"。
        # 入口必须逐类打补丁并捕获单个类的失败。同时守住两个过滤条件：
        # static class 的 IsAbstract 恒为 true，用 !IsAbstract 过滤会把所有补丁类静默跳过。
        entry = (ROOT / "Source" / "DMS.ElectronicWarfare" / "Mod.cs").read_text(encoding="utf-8")
        self.assertNotRegex(entry, r"harmony\.PatchAll\(\s*typeof")
        self.assertIn("harmony.CreateClassProcessor(type)", entry)
        self.assertIn("patchClassesFailed++", entry)
        self.assertNotIn("type.IsAbstract", entry.split("PatchAllSafely")[1])
        # 失败的类要记进日志，否则同类问题只能靠进游戏撞。
        self.assertIn("patch class skipped:", entry)

    def test_ritual_spectator_patch_resolves_target_explicitly(self):
        # 同一起事故的直接肇因：PawnNotAssignableReason 有三个重载，含观众种族门的是 public static
        # 六参数那个；实例重载 (Pawn, RitualRole, out bool) 只是转发壳。out 参数的 ParameterType 是
        # Boolean&，AccessTools.Method 传 typeof(bool) 匹配不上，故按 名字 + static + 参数个数 定位。
        patch = (ROOT / "Source" / "DMS.ElectronicWarfare" / "Patches" / "Patch_EWIdeology.cs").read_text(encoding="utf-8")
        self.assertIn("m.IsStatic && m.GetParameters().Length == 6", patch)
        self.assertIn("[HarmonyPatch]\n    public static class Patch_PawnNotAssignableReason_Spectator", patch)
        # 2026-12-11 in-game: cultural rituals still barred the Ghost from SPECTATING -
        # PawnNotAssignableReason is only the assignment dialog's gate; CanEverSpectate
        # (the spectator shortlist / auto-attendance gate) has its own terminal
        # "if (Humanlike) ... return false" that must be swapped too. The candidate pool
        # itself needs no patch: Dialog_BeginRitual seeds from FreeColonistsAndPrisoners-
        # Spawned, which builds on our already-injected FreeColonistsSpawned.
        self.assertIn("Patch_CanEverSpectate_Parity", patch)
        self.assertIn('"CanEverSpectate"', patch)

    def test_parity_registration_marks_colonist_bar_dirty(self):
        # 2026-12-01 第二次实机：补丁全部打上、幽灵也登记了，殖民者栏却一直空着。
        # 根因：ColonistBar.CheckRecacheEntries 只在 entriesDirty 时重建条目，而原版的标脏时机是 MapPawns
        # 的 pawn 增删通知——那一刻幽灵尚未登记（登记要等到 comp tick 或转阵营之后），之后没人再通知栏。
        # 名单每次变化都必须主动标脏，并且转阵营要当帧登记（不等 tick）。
        registry = (ROOT / "Source" / "DMS.ElectronicWarfare" / "Colonist" / "GameComponent_EWColonistParity.cs").read_text(encoding="utf-8")
        self.assertIn("Find.ColonistBar?.MarkColonistsDirty();", registry)
        self.assertIn("MainTabWindowUtility.NotifyAllPawnTables_PawnsChanged();", registry)
        # 只在游戏进行中标脏：读档过程中 Find.ColonistBar 可能尚未就绪。
        self.assertIn("Current.ProgramState != ProgramState.Playing", registry)
        # 标脏必须挂在「登记状态发生变化」的路径上，而不是无条件每次调用都标（那样每帧重建栏）。
        notify = registry.index("NotifyColonistDisplaysDirty();")
        early_return = registry.index("if (shouldActive == wasActive)")
        self.assertLess(early_return, notify)
        set_faction = (ROOT / "Source" / "DMS.ElectronicWarfare" / "Patches" / "Patch_EWSetFaction_RegisterParity.cs").read_text(encoding="utf-8")
        self.assertIn('[HarmonyPatch(typeof(Pawn), "SetFaction")]', set_faction)
        self.assertIn("NotifyParityPawnTouched(__instance)", set_faction)
        # 2026-12-11 phantom-colonist incident: FinalizeInit cleared the two sets but left
        # parityPawnsCache to Reconcile's conditional rebuild - with no ghosts on the new
        # game's map, changed stayed false, and the PREVIOUS game's ghost survived in the
        # cache, got injected into the new game's colonist bar and spammed
        # "Faction has null relation with PlayerColony" every frame (its faction died with
        # the old world; the pawn itself lives on a disposed map, so nothing renders).
        registry = self.source("Colonist", "GameComponent_EWColonistParity.cs")
        finalize = registry.index("public override void FinalizeInit()")
        reconcile_call = registry.index("Reconcile();", finalize)
        cache_clear = registry.index("parityPawnsCache.Clear();", finalize)
        self.assertLess(cache_clear, reconcile_call)
        collect = self.source("Colonist", "ColonistParityUtility.cs")
        collect_start = collect.index("CollectPawnsForMap(MapPawns mapPawns")
        self.assertIn("if (!IsEligible(pawn))", collect[collect_start:collect_start + 2000])
        # 2026-12-04: the comp also registers from PostExposeData - the world section's load-time
        # init (ideology role checks) completes before the map section, so spawn/tick-only
        # registration is provably one beat too late for any load-time registry consumer.
        comp = self.source("Colonist", "CompEWColonistParity.cs")
        expose = comp.index("public override void PostExposeData()")
        first_call = comp.index("NotifyParityPawnTouched(parent as Pawn);", expose)
        comp_tick = comp.index("public override void CompTick()")
        # The call must live INSIDE PostExposeData (before CompTick's own call site).
        self.assertLess(first_call, comp_tick)
        # 2026-12-04 crash lesson: the registration log must not call LabelShort during load -
        # mid-expose it NREs inside GenLabel.BestKindLabel and kills the whole pawn's
        # deserialization. Only LabelShort when Scribe.mode == NoSide, else ThingID.
        registry = self.source("Colonist", "GameComponent_EWColonistParity.cs")
        self.assertIn("{ParityLogName(pawn)} registered", registry)
        self.assertIn("Scribe.mode == LoadSaveMode.Inactive ? pawn.LabelShort : pawn.ThingID", registry)

    def test_race_property_transpilers_are_coexistence_aware(self):
        # 与 [MAP]机械族机械师 抢同一批方法（OpinionOf / SelectedPawnValid / ColonistBar / 社交卡 / 仪式观众）：
        # 若另一模组先改写了方法体，原版锚点会一处不剩。此时 Transpiler 不能判为失败、也不能盲改，
        # 而要识别「已有吃 Pawn 出 bool 的他方替换调用」并让位。所有同类 Transpiler 必须走公共逻辑。
        helper = (ROOT / "Source" / "DMS.ElectronicWarfare" / "Patches" / "RacePropertyGateTranspiler.cs").read_text(encoding="utf-8")
        self.assertIn("AlreadyReplaced(codes, replacement)", helper)
        self.assertIn('"MAP_MechanoidMechanitor."', helper)
        patches_dir = ROOT / "Source" / "DMS.ElectronicWarfare" / "Patches"
        for name in ("Patch_EWOpinionOf.cs", "Patch_EWSocialGates.cs", "Patch_EWIdeology.cs", "Patch_FloatMenu_SelectedPawnValid.cs"):
            text = (patches_dir / name).read_text(encoding="utf-8")
            self.assertIn("RacePropertyGateTranspiler.Replace(", text, f"{name} must route through the shared coexistence-aware helper")
        # ColonistBar 用的是不同的锚点（IsColonist+Subhuman 双特征），自带同款让位逻辑。
        bar = (patches_dir / "Patch_ColonistBar_CheckRecacheEntries.cs").read_text(encoding="utf-8")
        self.assertIn("AlreadyReplacedByOtherMod(codes, subhumanGetter, replacement)", bar)

    def test_ghost_can_take_ideo_roles(self):
        # 2026-12-03 user report "幽灵仍然无法任职" (ideo roles: leader / moral guide / specialist).
        # Post-mortem: the three vanilla IsFreeNonSlaveColonist gates on the role chain (the social
        # tab's choose-role button, the ritual's role_changer slot, Precept_Role.ValidatePawn) are
        # ALREADY covered by the 2026-12-01 call-context release (Patch_EWColonistContext marks all
        # three as entries and flips IsColonist inside) - do NOT add duplicate transpilers for them.
        # The real blockers were elsewhere:
        #  1. The infrastructure queue only drained in GameComponentTick, which is frozen while the
        #     game is PAUSED after loading a save - for up to minutes the ghost had no ideo (the
        #     whole role section of the social tab requires pawn.Ideo != null to even draw) and no
        #     timetable (Alert_NeedMeditationSpot NRE'd every frame on it, log-verified x3).
        #     Fix: drain in GameComponentUpdate too (runs every frame even while paused).
        #  2. Precept_RoleSingle.Assign dereferences ChosenPawnValue.needs.mood.thoughts.memories
        #     when replacing a holder - a mechanoid holder has no mood -> NRE on being replaced or
        #     unassigned. Fix: flip addThoughts off for moodless holders, keep the role-lost letter.
        component = self.source("Colonist", "GameComponent_EWColonistParity.cs")
        self.assertIn("public override void GameComponentUpdate()", component)
        self.assertIn("DrainPendingInfrastructure();", component)
        # Both entry points route through the same drain; the Scribe/ProgramState guards live there.
        self.assertEqual(2, component.count("DrainPendingInfrastructure();"))
        self.assertIn("(int)Scribe.mode != 0 || Current.ProgramState != ProgramState.Playing", component)
        # The context release must keep covering the three role-chain gates - if the target list
        # loses one, the role UI silently breaks again.
        markers = self.source("Patches", "Patch_EWColonistContext.cs")
        for entry in ('"DrawPawnRoleSelection"', "RitualRoleIdeoRoleChanger", '"ValidatePawn"'):
            self.assertIn(entry, markers)
        #  3. (2026-12-04, log-proven) Precept_Role.ValidatePawn runs during the WORLD section's
        #     PostLoadInit, which completes BEFORE the map section loads the ghost - the parity
        #     registry is provably empty at that moment (parityActive=False while faction/ideo/
        #     requirements all passed -> silent unassign). Gate #3 therefore MUST be a stateless
        #     transpile: comp-in-hand + player faction + no host faction + not slave, and must NOT
        #     consult GameComponent_EWColonistParity (registry). Gates #1/#2 run at UI time where
        #     the registry is populated - the context release keeps covering them.
        patch = self.source("Patches", "Patch_EWIdeoRoleAssignment.cs")
        self.assertEqual(2, patch.count("[HarmonyPatch("))
        self.assertIn('[HarmonyPatch(typeof(Precept_Role), "ValidatePawn")]', patch)
        self.assertIn("errorKey: 87910080", patch)
        # Stateless check: comp + faction/prisoner/slave - the registry is deliberately absent.
        self.assertIn("pawn.GetComp<CompEWColonistParity>() != null", patch)
        self.assertIn("pawn.Faction != null && pawn.Faction.IsPlayer", patch)
        self.assertIn("pawn.HostFaction == null && !pawn.IsSlave", patch)
        self.assertNotIn("IsParityPawn", patch)
        self.assertIn("[HarmonyPatch(typeof(Precept_RoleSingle), nameof(Precept_RoleSingle.Assign))]", patch)
        self.assertIn("ref bool addThoughts", patch)
        self.assertIn("old.needs?.mood != null", patch)
        self.assertIn("addThoughts = false;", patch)
        self.assertIn('"LetterLabelRoleLost"', patch)
        # Skip when the vanilla early-return would fire anyway (p == current holder).
        self.assertIn("old == p ||", patch)

    def test_inspect_tab_patches_run_last_and_read_sel_thing(self):
        # 2026-12-01 第三次实机：殖民者栏通了，但角色/社交页签不出现。两个根因：
        # ① Harmony 的 Postfix 按 priority 降序、再按 index 升序执行——同优先级(默认 400)时谁后打补丁谁后执行、
        #    后者覆盖前者。Fortified 的 Patch_ITab_Pawn_Character_IsVisible 把人形机兵的角色页签设为 false，
        #    而本模组与它无加载顺序约束，实测本模组先加载时 Fortified 的 false 成为最终值。
        #    修法：[HarmonyPriority(Priority.Last)]（=0，降序排到末尾），实测两种加载顺序下本模组都最后执行。
        # ② 旧社交页补丁用 AccessTools.Field(typeof(ITab), "selectedThing") 取选中对象——该字段不存在
        #    （1.7 是 protected 属性 SelThing = Find.Selector.SingleSelectedThing），反射恒返回 null，补丁从未生效。
        tabs = (ROOT / "Source" / "DMS.ElectronicWarfare" / "Patches" / "Patch_EWTabVisibility.cs").read_text(encoding="utf-8")
        self.assertEqual(2, tabs.count("[HarmonyPriority(Priority.Last)]"), "both tab patches must run after Fortified's hiding postfix")
        self.assertIn('AccessTools.Property(typeof(ITab), "SelThing")', tabs)
        self.assertNotIn('"selectedThing"', tabs)
        self.assertIn('typeof(ITab_Pawn_Character), "IsVisible", MethodType.Getter', tabs)
        self.assertIn('typeof(ITab_Pawn_Social), "IsVisible", MethodType.Getter', tabs)
        # 旧的独立角色页补丁与社交页补丁块已合并进上面这个文件，不能留下双份（双份会互相抢 __result）。
        self.assertFalse((ROOT / "Source" / "DMS.ElectronicWarfare" / "Patches" / "Patch_ITab_Pawn_Character_Visible.cs").exists())
        social = (ROOT / "Source" / "DMS.ElectronicWarfare" / "Patches" / "Patch_EWSocialGates.cs").read_text(encoding="utf-8")
        self.assertNotIn("ITab_Pawn_Social_IsVisible", social)

    def test_colonist_identity_is_scoped_to_social_context(self):
        # 2026-12-01 第四次实机：没有「选择职位」也没有「求爱」。两者都被 Pawn.IsColonist 链挡住
        # （CanDrawTryRomance→IsFreeColonist；DrawPawnRoleSelection / RitualRoleIdeoRoleChanger→IsFreeNonSlaveColonist；
        #  三者都汇聚到 IsColonist，它要求 Humanlike）。原版有 230+ 处读 IsColonist，全局翻 true 不可取，
        # 故采用「调用上下文放行」：只在列出的入口方法内，IsColonist 的 postfix 才对登记的幽灵返回 true。
        src = (ROOT / "Source" / "DMS.ElectronicWarfare" / "Patches" / "Patch_EWColonistContext.cs").read_text(encoding="utf-8")
        # 入口清单：缺任何一个对应功能就失效。ValidatePawn 尤其关键——仪式成功后 Assign 走它，
        # 且 Precept_RoleSingle 在读档时反复复核，不放行则读一次档职位就被清掉。
        for entry in ('typeof(SocialCardUtility), "CanDrawTryRomance"',
                      'typeof(SocialCardUtility), "DrawPawnRoleSelection"',
                      'typeof(FloatMenuOptionProvider_Romance), "GetSingleOptionFor"',
                      'typeof(RitualRoleIdeoRoleChanger), "AppliesToPawn"',
                      'typeof(Precept_Role), "ValidatePawn"'):
            self.assertIn(entry, src, f"missing colonist-context entry {entry}")
        # 标记用 TargetMethods（Harmony 3 对堆叠在同一个类上的多个 [HarmonyPatch] 只取一个目标，另一个被静默丢弃）。
        self.assertIn("public static IEnumerable<MethodBase> TargetMethods()", src)
        # 进入/退出成对，且退出必须是 Finalizer（已实测 Harmony 在正常返回时也执行 finalizer；用 Postfix 则异常路径会卡死标志）。
        self.assertIn("[HarmonyPrefix]", src)
        self.assertIn("[HarmonyFinalizer]", src)
        self.assertIn("ColonistContextScope.Exit();", src)
        # IsColonist 的 postfix 必须受上下文约束，不能无条件放行。
        self.assertIn("ColonistContextScope.ShouldCountAsColonist(__instance)", src)
        self.assertIn('if (!__result && !__instance.IsSubhuman &&', src)
        # IsColonist 的 postfix 里，唯一的 __result = true 必须出现在上下文守卫之后（不能无条件放行）。
        postfix = src[src.index('public static class Patch_EWIsColonist_InSocialContext'):]
        self.assertEqual(1, postfix.count("__result = true;"), "exactly one assignment in the IsColonist postfix")
        self.assertLess(postfix.index("ShouldCountAsColonist(__instance)"), postfix.index("__result = true;"))
        # 一个入口都解析不到时整套机制不启用，避免半套放行。
        self.assertIn("return ColonistContextTargets.List.Count > 0;", src)

    def test_ghost_gets_an_ideology_for_role_ui(self):
        # 社交页的职位区（信念/职位/选择职位）以 pawn.Ideo != null 为前提，任命仪式同样要求有信仰。
        # 幽灵是机械体，没有与生俱来的信仰，基建里必须赋殖民地主流信仰。SetIdeo 对 Baby 直接 return，
        # 幽灵的生命阶段 MechanoidFullyFormed 未指定 developmentalStage，默认 Adult，不受影响。
        util = (ROOT / "Source" / "DMS.ElectronicWarfare" / "Colonist" / "ColonistParityUtility.cs").read_text(encoding="utf-8")
        self.assertIn("pawn.ideo.SetIdeo(primary);", util)
        self.assertIn("assigned colony ideology", util)

    def test_ghost_age_is_raised_past_the_romance_gate(self):
        # 2026-12-01 第五次实机：职位按钮已出现，但求爱按钮没有。截图里幽灵「14 岁」——原版给机械体随机
        # 0～2500 岁（PawnGenerator: Rand.Range(0f, 2500f)），而求爱按钮 CanDrawTryRomance 的第一个条件是
        # AgeBiologicalYearsFloat >= 16，不满足时连 IsFreeColonist（本模组放行的那段）都不会执行到；
        # RomanceEligible 与 LovinAgeFactor 同样以 16 岁为硬门槛。
        util = (ROOT / "Source" / "DMS.ElectronicWarfare" / "Colonist" / "ColonistParityUtility.cs").read_text(encoding="utf-8")
        self.assertIn("EnsureAdultAge(pawn);", util)
        self.assertIn("private const float RomanceAgeGate = 16f;", util)
        # 只抬高、不改小：已成年者与读档都不受影响；且只在玩家阵营（IsEligible）内生效，敌方幽灵保持随机年龄。
        self.assertIn("AgeBiologicalYearsFloat >= RomanceAgeGate)", util)
        self.assertIn("pawn.ageTracker.AgeChronologicalTicks < ticks", util)

    def test_stealth_cloak_armor_and_coverage_contract(self):
        # 2026-11-29: 70/40/100 armor across torso, legs, hands and neck (raised from the
        # 40/10/60 torso-only of 2026-11-28), and the recipe swapped polyester for plasfiber
        # to match the description's weave. The cloak is not made from stuff, so its armor has
        # to be written directly; vanilla's StatPart_Quality on ArmorRatingBase scales it with quality.
        cloak = ET.parse(ROOT / "Defs/ThingDefs_Apparel/EW_StealthCloak.xml").find("ThingDef[defName='DMS_EW_Apparel_StealthCloak']")
        self.assertEqual({"Sharp": "0.70", "Blunt": "0.40", "Heat": "1.00"},
                         {k: cloak.findtext(f"statBases/ArmorRating_{k}") for k in ("Sharp", "Blunt", "Heat")})
        self.assertEqual(
            ["Torso", "Legs", "Hands", "Neck"],
            [li.text for li in cloak.findall("apparel/bodyPartGroups/li")],
        )
        self.assertEqual(200, int(cloak.findtext("statBases/MaxHitPoints")))
        self.assertIsNone(cloak.find("stuffCategories"), "Armor is written directly, so the cloak must stay non-stuffable")
        self.assertIsNone(cloak.find("statBases/StuffEffectMultiplierArmor"))

    def test_mech_think_tree_gets_automatic_reload(self):
        # 2026-11-30 follow-up question: no, mechs never auto-refilled - vanilla JobGiver_Reload has
        # no race gate but only sits in MainColonistBehaviorCore (human colonists). The patch inserts
        # it into DMS_HumanlikeMech (hard dependency, no gating needed) at three fallback points;
        # drafted behaviour is untouched (the drafted branch sits above all three).
        patch = ET.parse(ROOT / "Patches" / "EW_MechAutoReload.xml").getroot()
        operations = patch.findall("Operation")
        self.assertEqual(3, len(operations))
        xpaths = []
        for operation in operations:
            self.assertEqual("PatchOperationInsert", operation.get("Class"))
            xpaths.append(operation.findtext("xpath"))
            self.assertEqual(
                ["JobGiver_Reload"], [li.get("Class") for li in operation.findall("value/li")]
            )
        self.assertTrue(all(x.startswith('Defs/ThinkTreeDef[defName="DMS_HumanlikeMech"]') for x in xpaths))
        # The three insertion points: work mode (before taking work), idle player mech (before
        # colony wandering) and the trailing idle fallback (before WanderAnywhere).
        self.assertIn('li[@Class="ThinkNode_ConditionalWorkMode"][workMode="Work"]/subNodes/li[@Class="JobGiver_Work"][1]', xpaths[0])
        self.assertIn('li[@Class="ThinkNode_Tagger"][tagToGive="Idle"]/subNodes/li[@Class="JobGiver_WanderAnywhere"]', xpaths[2])
        # 2026-12-11: CPC anchors must be structural (direct-child types), never positional —
        # Synthriada (3835512735) prepends its own ConditionalPlayerControlledMech into the
        # tree, which shifted the old [2] index onto its node and broke the patch in game.
        for xpath in xpaths:
            self.assertNotRegex(xpath, r"ConditionalPlayerControlledMech\]\[\d")
        self.assertIn(
            'li[@Class="ThinkNode_ConditionalPlayerControlledMech"]/subNodes/li[@Class="ThinkNode_ConditionalNotFormingCaravan"]',
            xpaths[0],
        )
        self.assertIn(
            'li[@Class="ThinkNode_ConditionalPlayerControlledMech"]/subNodes/li[@Class="ThinkNode_Tagger"]/subNodes/li[@Class="JobGiver_WanderColony"]',
            xpaths[1],
        )

    def test_dragoon_frame_render_support_contract(self):
        # 2026-11-30 in-game feedback: piloting worked but the frame did not render. Root causes:
        # vanilla SetupDynamicNodes skips HumanlikeOnly dynamic types for non-humanlike pawns
        # (WG nodes never created), ShouldAddNodeToTree rejects WG tags on mech trees, and the
        # HumanlikeMech tree lacks the offset/hide subworkers. Mirrors of AssemblyMaster's trio,
        # keyed on our own marker and without referencing the Exosuit assembly.
        source = ROOT / "Source" / "DMS.ElectronicWarfare"
        render = (source / "Patches" / "Patch_ExosuitRenderNodes.cs").read_text()
        self.assertIn('[HarmonyPatch(typeof(PawnRenderTree), "SetupDynamicNodes")]', render)
        self.assertIn('[HarmonyPatch(typeof(PawnRenderTree), "ShouldAddNodeToTree")]', render)
        self.assertIn("Exosuit.Exosuit_Core", render)
        self.assertIn("WGApparel", render)
        self.assertIn("class PawnRenderSubWorker_EWHidePilot : PawnRenderSubWorker", render)
        self.assertIn("scale = Vector3.zero;", render)
        # Soft reference only: the wearing check goes by thingClass full name.
        self.assertNotIn("using Exosuit;", render)

        patch = ET.parse(ROOT / "Patches" / "EW_ExosuitRenderTree.xml").getroot()
        text = (ROOT / "Patches" / "EW_ExosuitRenderTree.xml").read_text(encoding="utf-8")
        self.assertIn('Defs/ThingDef[defName="DMS_Apparel_PF3_Core"]', text)
        self.assertIn('Defs/PawnRenderTreeDef[defName="HumanlikeMech"]', text)
        # Framework-provided offset subworkers plus our own hide worker, on root/head/body.
        self.assertIn("Exosuit.PawnRenderSubWorker_OffsetRoot", text)
        self.assertIn("Exosuit.PawnRenderSubWorker_Offset", text)
        self.assertEqual(2, text.count("DMS.ElectronicWarfare.Patches.PawnRenderSubWorker_EWHidePilot"))
        # The hide worker must live in our DLL, not reference foreign compat types.
        self.assertNotIn("DMS_Exosuit_Patch", text.replace("<!--", "").split("-->")[0] if False else text.split("-->")[-1])

    def test_mechs_wearing_drone_belts_can_reload_them(self):
        # 2026-11-30 in-game feedback: the Ghost could not refill drone belt charges. Vanilla
        # refills go through FloatMenuOptionProvider_Reload (right-click the ammo stack), which
        # does not override MechanoidCanDo - hidden for every mechanoid. The belt itself is fine.
        # Fix: subclass the vanilla provider and open MechanoidCanDo only for mechs wearing one
        # of our drone belts; humans keep using the vanilla provider with no duplicated options.
        provider = (
            ROOT / "Source" / "DMS.ElectronicWarfare" / "Menus" / "FloatMenuOptionProvider_EWDroneBeltReload.cs"
        ).read_text()
        self.assertIn(": FloatMenuOptionProvider_Reload", provider)
        self.assertIn("protected override bool MechanoidCanDo => true;", provider)
        self.assertIn("pawn.RaceProps.IsMechanoid", provider)
        self.assertIn("!GameComponent_EWColonistParity.IsParityPawn(pawn)", provider)
        self.assertIn("GetComp<CompEWDroneBelt>() != null", provider)
        # The option list, ammo matching and reload job must stay vanilla - no re-implementation.
        self.assertNotIn("MakeReloadJob", provider)

    def test_ghost_boarding_and_vehicle_framework_contract(self):
        # 2026-11-30 in-game feedback: even with the pilot key installed, the pawn-side right-click
        # never showed. Root cause: vanilla forwards thing-provided GetFloatMenuOptions through
        # FloatMenuOptionProvider_FromThing whose MechanoidCanDo defaults false - hidden for every
        # mechanoid (the Iron Pilot works around it with the bay-side pick-pawn gizmo). Since 2026-12-03
        # the single-gate patch opens FromThing for parity pawns, so the maintenance/ejector bay and
        # VehiclePawn options appear on their own (the deleted boarding provider used to forward the
        # very same options). What stays ours: VF's VehicleRoleHandler.CanOperateRole still rejects
        # pawn.IsColonyMech - the reflection postfix on the static CanOperateRole, gated on the
        # canBoardVehicles flag.
        source = ROOT / "Source" / "DMS.ElectronicWarfare"
        patch = (source / "Patches" / "Patch_VehiclesRoleHandler.cs").read_text()
        self.assertIn('AccessTools.TypeByName("Vehicles.VehicleRoleHandler")', patch)
        self.assertIn("canBoardVehicles != true", patch)
        # The postfix must only flip false->true, and only when every other condition holds
        # (so the sole failing condition can be the IsColonyMech exclusion).
        self.assertIn("if (__result", patch)
        self.assertIn("pawn.IsPrisoner", patch)
        self.assertIn("CapableOf(PawnCapacityDefOf.Manipulation)", patch)

        ghost = ET.parse(ROOT / "Defs" / "ThingDefs_Race" / "EW_Ghost.xml")
        agent = ghost.find(".//li[@Class='DMS.ElectronicWarfare.Comps.CompProperties_EWIndependentAgent']")
        self.assertEqual("true", agent.findtext("canBoardVehicles"))

        comp = (source / "Comps" / "CompEWIndependentAgent.cs").read_text()
        self.assertIn("public bool canBoardVehicles;", comp)

    def test_ghost_can_pilot_dragoons_with_native_compat_layer(self):
        # 2026-11-30 final scope (user decision): piloting must depend ONLY on DMS core +
        # Synthetic + MobileDragoon/Exosuit framework - no AssemblyMaster, no other compat mods.
        # The marker-only patch is gated on MobileDragoon's own frame def; the earlier attempt to
        # also attach AssemblyMaster's growth comp broke the Ghost def in a live game because its
        # hediff gate was falsely satisfied by FairyWing (onese.dmsfairywing ships the same
        # DMS_DragoonTrainingActive) while the comp type only exists in AssemblyMaster's DLL.
        patch = ET.parse(ROOT / "Patches" / "EW_GhostDragoonPilot.xml").getroot()
        conditional = patch.find("Operation")
        self.assertEqual("PatchOperationConditional", conditional.get("Class"))
        self.assertEqual(
            'Defs/ThingDef[defName="DMS_Apparel_PF3_Core"]', conditional.findtext("xpath")
        )
        add = conditional.find("match")
        self.assertEqual("PatchOperationAdd", add.get("Class"))
        self.assertEqual('Defs/ThingDef[defName="DMS_Mech_Ghost"]/modExtensions', add.findtext("xpath"))
        marker = add.find("value/li")
        self.assertEqual("DMS.ElectronicWarfare.Comps.ExosuitPilotMarker", marker.get("Class"))
        self.assertEqual("true", marker.findtext("canPilot"))

        # Nothing may reference foreign compat-mod types anywhere in the patch - the previous
        # DMS_Exosuit_Patch.CompProperties_DragoonTraining li killed the whole Ghost def.
        patch_text = (ROOT / "Patches" / "EW_GhostDragoonPilot.xml").read_text(encoding="utf-8")
        self.assertNotIn('Class="DMS_Exosuit_Patch', patch_text)

        # Gate delivery: the marker unlocks the bay through our Harmony patch - soft references only,
        # no Exosuit using/import anywhere. The right-click option itself comes from vanilla FromThing
        # since the single-gate patch; without the marker it still shows but the bay rejects the Ghost.
        source = ROOT / "Source" / "DMS.ElectronicWarfare"
        bay_patch = (source / "Patches" / "Patch_ExosuitMaintenanceBay.cs").read_text()
        self.assertIn('AccessTools.TypeByName("Exosuit.Building_MaintenanceBay")', bay_patch)
        self.assertIn("GetModExtension<ExosuitPilotMarker>()?.canPilot != true", bay_patch)

        # Every operation type in every patch file must be a vanilla PatchOperation subtype -
        # "PatchOperationFind" silently killed this whole patch at load time ("Could not find type
        # named PatchOperationFind", Player.log 2026-11-30) while local dry-runs only ever
        # validated the xpaths. Guard all patch files against unknown Class names.
        vanilla_ops = {
            "PatchOperationAdd", "PatchOperationInsert", "PatchOperationRemove",
            "PatchOperationReplace", "PatchOperationSequence", "PatchOperationConditional",
            "PatchOperationFindMod", "PatchOperationAddModExtension",
        }
        for patch_file in (ROOT / "Patches").glob("*.xml"):
            classes = {op.get("Class") for op in ET.parse(patch_file).getroot().iter("Operation")}
            classes |= {li.get("Class") for li in ET.parse(patch_file).getroot().iter("li")
                        if str(li.get("Class", "")).startswith("PatchOperation")}
            unknown = classes - vanilla_ops
            self.assertFalse(unknown, f"{patch_file.name}: {unknown}")

    def test_ghost_can_hack_or_lockpick_doors_without_breaking_cloak(self):
        # The 3 seconds are a vanilla warmup (scaled by AimingDelayFactor, so synergy stages speed it up) delivered
        # through the vanilla touch-cast job (Bloodfeed / Coagulate use the same range -1 + warmupTime + jobDef).
        abilities = ET.parse(ROOT / "Defs" / "AbilityDefs" / "EW_GhostAbilities.xml")
        ability = abilities.find("AbilityDef[defName='DMS_EW_Ability_Lockpick']")
        self.assertIsNotNone(ability)
        self.assertIsNone(ability.find("cooldownTicksRange"))
        self.assertIsNone(ability.find("charges"))
        self.assertEqual("CastAbilityOnThingMelee", ability.findtext("jobDef"))
        verb = ability.find("verbProperties")
        self.assertEqual("Verb_CastAbility", verb.findtext("verbClass"))
        self.assertEqual(3.0, float(verb.findtext("warmupTime")))
        self.assertEqual(-1.0, float(verb.findtext("range")))
        self.assertIsNone(verb.find("drawAimPie"), "Keep the vanilla warmup pie visible")
        params = verb.find("targetParams")
        self.assertEqual("true", params.findtext("onlyTargetDoors"))
        self.assertEqual("false", params.findtext("canTargetPawns"))
        self.assertEqual("false", params.findtext("canTargetLocations"))
        self.assertEqual("false", params.findtext("mapObjectTargetsMustBeAutoAttackable"))
        # The aiming sound is an Ideology def; without MayRequire the node would be a dangling cross-reference.
        # The completion sound is a Core def, so it must not carry MayRequire (it would be dropped needlessly).
        self.assertEqual("Hacking", verb.findtext("warmupEffecter"))
        self.assertEqual("Hacking_InProgress", verb.findtext("soundAiming"))
        self.assertEqual("Ludeon.Rimworld.Ideology", verb.find("soundAiming").get("MayRequire"))
        comp = ability.find("comps/li[@Class='DMS.ElectronicWarfare.Abilities.CompProperties_AbilityEWLockpick']")
        self.assertIsNotNone(comp)
        self.assertEqual("Hacking_Completed", comp.findtext("sound"))
        self.assertIsNone(comp.find("sound").get("MayRequire"))
        self.assertTrue((ROOT / "Textures" / (ability.findtext("iconPath") + ".png")).is_file())

        ghost = ET.parse(ROOT / "Defs" / "ThingDefs_Race" / "EW_Ghost.xml")
        kind = ghost.find("PawnKindDef[defName='DMS_Mech_Ghost']")
        self.assertIn("DMS_EW_Ability_Lockpick", [li.text for li in kind.findall("abilities/li")])
        # PawnKindDef abilities are granted at generation only; this comp hands the ability to Ghosts in older saves.
        holder = ghost.find("ThingDef[defName='DMS_Mech_Ghost']/comps/li[@Class='DMS.ElectronicWarfare.Comps.CompProperties_EWLockpick']")
        self.assertEqual("DMS_EW_Ability_Lockpick", holder.findtext("ability"))

        source = ROOT / "Source" / "DMS.ElectronicWarfare"
        utility = (source / "Abilities" / "EWHackUtility.cs").read_text()
        # Scope（2026-12-03 用户放宽）：密封门 + 一切非我方门户（敌对/中立/友方皆可）；卡死门与
        # 带骇入组件的门仍走原版骇入。自家门直接拒绝（没有开的必要）。
        self.assertIn("door is Building_RollingDoor_AccessLink link", utility)
        self.assertIn("door is Building_JammedDoor || door.TryGetComp<CompHackable>() != null", utility)
        self.assertIn("door.Faction == Faction.OfPlayer", utility)  # 只拒自家门
        self.assertNotIn("!door.Faction.HostileTo(Faction.OfPlayer)", utility)  # 不再要求敌对
        # 归属处理：敌对与无派系（中立）门接管 + 保持敞开；友方门只开门不窃取归属。
        self.assertIn("door.Faction == null || door.Faction.HostileTo(picker.Faction)", utility)
        self.assertIn("claimed = true", utility)
        # Sealed doors: Fortified's own release path. Other doors: capture, hold open, open.
        self.assertIn("link.activated = true;", utility)
        self.assertIn('AccessTools.FieldRefAccess<Building_Door, bool>("holdOpenInt")', utility)
        self.assertIn("holdOpenRef(door) = true;", utility)
        self.assertIn("StartManualOpenBy(picker)", utility)
        self.assertIn("EWHackUtility.Unlock(target.Thing, parent.pawn)", (source / "Abilities" / "CompAbilityEffect_EWLockpick.cs").read_text())
        self.assertIn("pawn.abilities.GainAbility(ability);", (source / "Comps" / "CompEWLockpick.cs").read_text())

        # The cloak must skip both of its break checks (job whitelist, warmup stance) for the lockpick job:
        # an unconditional early return placed before both of them.
        cloak = (source / "Comps" / "CompEWStealthCloak.cs").read_text()
        self.assertRegex(cloak, r"if \(EWHackUtility\.IsQuietHackJob\(job, QuietHackJobDefs\)\)\s*\{\s*return false;\s*\}")
        self.assertLess(cloak.index("IsQuietHackJob("), cloak.index("jobDef != JobDefOf.Goto"))
        self.assertLess(cloak.index("IsQuietHackJob("), cloak.index("stance is Stance_Warmup"))

        for language in ("English", "ChineseSimplified"):
            keyed = ET.parse(ROOT / "Languages" / language / "Keyed" / "DMS-EW.xml")
            for key in ("DMS.EW.LockpickDone", "DMS.EW.LockpickUnlocked", "DMS.EW.LockpickImmune", "DMS.EW.LockpickScaling"):
                self.assertTrue(keyed.findtext(key), key)
        zh = ET.parse(ROOT / "Languages" / "ChineseSimplified" / "DefInjected" / "AbilityDef" / "EW_Abilities.xml")
        self.assertEqual("骇入/开锁", zh.findtext("DMS_EW_Ability_Lockpick.label"))

    def test_drone_deployment_keeps_the_cloak(self):
        # 2026-11-29: launching drones from a belt is a silent cast. The whole DMS_EW_DeployDrone
        # job - walk-up, the 0.5s verb warmup (a Stance_Warmup, like the lockpick warmup) and the
        # launch itself - must skip both cloak-break dimensions, so the exemption needs the same
        # early-return placement as the quiet-hack one: before the job whitelist and the stance check.
        comp = (ROOT / "Source" / "DMS.ElectronicWarfare" / "Comps" / "CompEWStealthCloak.cs").read_text()
        self.assertIn("public List<string> quietCastJobs", comp)
        self.assertIn('"DMS_EW_DeployDrone"', comp)
        self.assertIn("GetNamedSilentFail", comp)
        self.assertRegex(comp, r"if \(IsQuietCastJob\(job\)\)\s*\{\s*return false;\s*\}")
        self.assertLess(comp.index("IsQuietCastJob(job)"), comp.index("jobDef != JobDefOf.Goto"))
        self.assertLess(comp.index("IsQuietCastJob(job)"), comp.index("stance is Stance_Warmup"))

        # The exemption targets the belt's two-target deployment job, and the belt verb still
        # exists unchanged on the belt base.
        job = ET.parse(ROOT / "Defs" / "JobDefs" / "EW_Jobs.xml")
        self.assertEqual(
            "DMS.ElectronicWarfare.Jobs.JobDriver_EWDeployDrone",
            job.findtext(".//JobDef[defName='DMS_EW_DeployDrone']/driverClass"),
        )

    def test_hacking_jobs_keep_the_cloak_and_ghost_gets_a_hack_option(self):
        source = ROOT / "Source" / "DMS.ElectronicWarfare"
        # Every vanilla hackable target runs the single Hack job; matching on its driver class also covers subclasses
        # and mods that reuse it (DMS servers, Fortified lockdown gates).
        utility = (source / "Abilities" / "EWHackUtility.cs").read_text()
        self.assertIn("typeof(JobDriver_Hack).IsAssignableFrom(job.def.driverClass)", utility)
        self.assertIn("|| IsLockpickJob(job)", utility)

        # Fortified's mech-capsule / deactivated-mech hacks and lockdown override use their own drivers, so they are
        # listed by defName and resolved silently: an upstream rename must not break the cloak.
        cloak = (source / "Comps" / "CompEWStealthCloak.cs").read_text()
        for name in ("FFF_HackMechCapsule", "FFF_HackDeactivatedMech", "FFF_LockdownOverride"):
            self.assertIn(f'"{name}"', cloak)
        self.assertIn("DefDatabase<JobDef>.GetNamedSilentFail(defName)", cloak)
        self.assertNotIn("DefDatabase<JobDef>.GetNamed(defName)", cloak)

        # Vanilla hides right-click hacking from every mechanoid (FromThing and WorkGivers both default
        # MechanoidCanDo to false), so the Ghost needs its own entry that reuses CompHackable.CanHackNow and the
        # vanilla job instead of re-implementing eligibility.
        provider = (source / "Menus" / "FloatMenuOptionProvider_EWGhostHack.cs").read_text()
        self.assertIn("protected override bool MechanoidCanDo => true;", provider)
        self.assertIn("protected override bool RequiresManipulation => true;", provider)
        # Hacking is Core in 1.7, so the option must not be gated on a DLC check.
        # Parity pawns already receive vanilla WorkGiver_Hack (including drafted) and HackAncientTerminal.
        self.assertIn("!GameComponent_EWColonistParity.IsParityPawn(pawn)", provider)
        self.assertIn("pawn.GetComp<CompEWLockpick>() != null;", provider)
        self.assertNotIn("IdeologyActive", provider)
        self.assertIn("hackable.Props.onlyRemotelyHackable", provider)
        self.assertIn("hackable.CanHackNow(pawn)", provider)
        self.assertIn("JobMaker.MakeJob(JobDefOf.Hack, clickedThing)", provider)
        self.assertNotIn("CompHackable.Hack(", provider)

    def test_optic_weakness_mark_uses_gpu_instanced_fleck_effecter(self):
        hediffs = ET.parse(ROOT / "Defs" / "HediffDefs" / "EW_LanceEffects.xml")
        mark = hediffs.find("HediffDef[defName='DMS_EW_H_OpticWeaknessMark']")
        self.assertIsNotNone(mark)
        self.assertIsNotNone(mark.find("comps/li[@Class='HediffCompProperties_DisappearsOnDeath']"))
        effecter_comp = mark.find("comps/li[@Class='HediffCompProperties_Effecter']")
        self.assertIsNotNone(effecter_comp)
        self.assertEqual("DMS_EW_Effecter_OpticWeaknessMark", effecter_comp.findtext("stateEffecter"))

        effects = ET.parse(ROOT / "Defs" / "Effects" / "EW_OpticMarkerEffects.xml")
        effecter = effects.find("EffecterDef[defName='DMS_EW_Effecter_OpticWeaknessMark']")
        self.assertIsNotNone(effecter)
        children = effecter.findall("children/li")
        self.assertEqual(3, len(children))

        flecks = {f.findtext("defName"): f for f in effects.findall("FleckDef")}
        for child in children:
            self.assertIsNone(child.find("moteDef"), "Motes spawn CPU Thing entities and do not batch via GPU instancing")
            self.assertEqual("OnTarget", child.findtext("spawnLocType"))
            fleck_name = child.findtext("fleckDef")
            self.assertIn(fleck_name, flecks)

            fleck = flecks[fleck_name]
            self.assertEqual("FleckBase_Thrown", fleck.get("ParentName"))
            self.assertEqual("MoteOverhead", fleck.findtext("altitudeLayer"))
            self.assertEqual("true", fleck.findtext("useAttachLink"))
            self.assertIsNone(fleck.find("attachedDrawOffset"))

            graphic = fleck.find("graphicData")
            self.assertEqual("Graphic_Fleck", graphic.findtext("graphicClass"))
            self.assertEqual("true", graphic.findtext("renderInstanced"))
            self.assertEqual("MoteGlow", graphic.findtext("shaderType"))

    # ------------------------------------------------------------------
    # 「弃子」开局 + 幽灵「救援」技能（2026-12-02）
    # ------------------------------------------------------------------

    def source(self, *parts):
        return (ROOT / "Source" / "DMS.ElectronicWarfare" / Path(*parts)).read_text(encoding="utf-8")

    def test_rescue_is_a_quiet_cast_job_that_carries_without_a_downed_check(self):
        # 2026-12-02：「救援」走原版贴身施放驱动，只换 JobDef 名——斗篷按 JobDef 名豁免静默施放。
        jobs = ET.parse(ROOT / "Defs" / "JobDefs" / "EW_Jobs.xml").getroot()
        job = jobs.find("JobDef[defName='DMS_EW_Rescue']")
        self.assertIsNotNone(job)
        self.assertEqual("Verse.AI.JobDriver_CastAbilityMelee", job.findtext("driverClass"))
        # 2026-12-03 实机教训：EndCurrentJob 默认把携带物当场丢下（carryThingAfterJob=false）——
        # 背起殖民者下一秒就落地。置 true 后施放完继续背着；后续 Wait/Goto/Wander 等原版作业的
        # dropThingBeforeJob 全为 false，不会再丢——被背的人直到放下/入舱/幽灵倒下才重新行动。
        self.assertEqual("true", job.findtext("carryThingAfterJob"))
        self.assertEqual("false", job.findtext("dropThingBeforeJob"))

        ability = ET.parse(ROOT / "Defs" / "AbilityDefs" / "EW_GhostAbilities.xml").getroot().find(
            "AbilityDef[defName='DMS_EW_Ability_Rescue']"
        )
        self.assertIsNotNone(ability)
        self.assertEqual("DMS_EW_Rescue", ability.findtext("jobDef"))
        self.assertEqual("false", ability.findtext("hostile"))
        self.assertEqual("false", ability.findtext("aiCanUse"))
        self.assertEqual("true", ability.findtext("verbProperties/targetParams/canTargetPawns"))
        for other in ("canTargetBuildings", "canTargetItems", "canTargetLocations", "canTargetSelf"):
            self.assertEqual("false", ability.findtext(f"verbProperties/targetParams/{other}"), other)
        self.assertIsNotNone(ability.find("comps/li[@Class='DMS.ElectronicWarfare.Abilities.CompProperties_AbilityEWRescue']"))

        # 斗篷的静默施放默认列表必须含救援作业，否则背人时会清零隐身进度。
        cloak = self.source("Comps", "CompEWStealthCloak.cs")
        quiet = cloak.split("quietCastJobs = new List<string>", 1)[1].split("};", 1)[0]
        self.assertIn('"DMS_EW_Rescue"', quiet)
        self.assertIn('"DMS_EW_DeployDrone"', quiet)

        # 技能挂到 Ghost 上，并由标记 comp 给旧存档补发。
        ghost = ET.parse(ROOT / "Defs" / "ThingDefs_Race" / "EW_Ghost.xml").getroot()
        self.assertIn("DMS_EW_Ability_Rescue", [li.text for li in ghost.findall("PawnKindDef/abilities/li")])
        marker = ghost.find("ThingDef/comps/li[@Class='DMS.ElectronicWarfare.Comps.CompProperties_EWRescue']")
        self.assertIsNotNone(marker)
        self.assertEqual("DMS_EW_Ability_Rescue", marker.findtext("ability"))
        marker_source = self.source("Comps", "CompEWRescue.cs")
        self.assertIn("public override void PostSpawnSetup(bool respawningAfterLoad)", marker_source)
        self.assertIn("pawn.abilities.GainAbility(ability)", marker_source)

        # 资格判定只看体型与友军，不看倒地：原版「搬运单位」的入口只收倒地者，搬运槽本身不限制。
        utility = self.source("Abilities", "EWRescueUtility.cs")
        self.assertNotIn("Downed", utility)
        self.assertIn("public const float MaxBodySize = 1f;", utility)
        self.assertIn("carried.Faction != carrier.Faction", utility)
        self.assertIn("carried.BodySize > MaxBodySize", utility)

        effect = self.source("Abilities", "CompAbilityEffect_EWRescue.cs")
        for override in (
            "public override bool Valid(LocalTargetInfo target, bool throwMessages = false)",
            "public override bool CanApplyOn(LocalTargetInfo target, LocalTargetInfo dest)",
            "public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)",
        ):
            self.assertIn(override, effect)
        # 2026-12-03 实机教训：布尔重载 TryStartCarry 对「仍在场上」的目标一律失败（地图容器持有，
        # 日志「already in another container」），表现为背不起未倒地的小人；必须走整数重载（SplitOff
        # 先下架），与原版搬运作业 Toils_Haul.StartCarryThing 同款。
        self.assertIn("carrier.carryTracker.TryStartCarry(carried, 1, reserve: false)", effect)
        self.assertNotIn("carrier.carryTracker.TryStartCarry(carried)", effect)

    def test_carried_rendering_patches_are_class_level_and_only_touch_carriers(self):
        # 隐形时隐藏背上的单位、被携带者画成躺卧。两个补丁都用类级注解（方法级注解会被静默跳过，见 2026-11-30 事故）。
        source = self.source("Patches", "Patch_EWCarriedRendering.cs")
        self.assertEqual(2, source.count("[HarmonyPatch(typeof("))
        self.assertIn('[HarmonyPatch(typeof(PawnRenderNodeWorker_Carried), nameof(PawnRenderNodeWorker_Carried.PostDraw))]', source)
        self.assertIn('[HarmonyPatch(typeof(PawnUtility), nameof(PawnUtility.GetPosture))]', source)
        for method_level in ("[HarmonyPrefix", "[HarmonyPostfix", "[HarmonyTranspiler"):
            self.assertNotIn(method_level, source)
        # 只拦「隐形且背着东西」：空手时该节点画的是武器，维持原版表现。
        prefix = source.split("Patch_EWCarriedNodeInvisible", 1)[1]
        self.assertIn("parms.pawn.carryTracker?.CarriedThing != null", prefix)
        self.assertIn("parms.flags.FlagSet(PawnRenderFlags.Invisible)", prefix)
        self.assertIn("&&", prefix.split("return !(", 1)[1].split(");", 1)[0])
        posture = source.split("Patch_EWCarriedPosture", 1)[1]
        self.assertIn("__result == PawnPosture.Standing && p.CarriedBy != null", posture)
        self.assertIn("PawnPosture.LayingOnGroundNormal", posture)

    def test_ghost_can_hand_a_carried_pawn_to_vanilla_containers(self):
        # 原版 CarryingPawn 提供器（放进穿梭机 / 床 / 休眠舱）对机械体隐藏；自 2026-12-03 总闸放行后
        # 原版提供器已自己覆盖幽灵，原先只翻 MechanoidCanDo 的转发子类已删（右键菜单会双份）。

        # 装货判定：原版只对 IsColonist 检查「能不能接装运输舱作业」，佣兵入舱后幽灵搬运会误报无法装货。
        patch = self.source("Patches", "Patch_TransporterGhostLoader.cs")
        self.assertIn('[HarmonyPatch(typeof(CompTransporter), nameof(CompTransporter.AnyPawnCanLoadAnythingNow), MethodType.Getter)]', patch)
        self.assertIn("ref bool __result", patch)
        self.assertIn("if (__result || !__instance.parent.Spawned || !__instance.AnythingLeftToLoad)", patch)
        self.assertIn("LoadTransportersJobUtility.HasJobOnTransporter(pawn, transporter)", patch)

    def test_stasis_capsule_is_a_locked_hackable_casket(self):
        capsule = ET.parse(ROOT / "Defs" / "ThingDefs_Buildings" / "EW_StasisCapsule.xml").getroot().find(
            "ThingDef[defName='DMS_EW_StasisCapsule']"
        )
        self.assertIsNotNone(capsule)
        self.assertEqual("DMS.ElectronicWarfare.Buildings.Building_EWStasisCapsule", capsule.findtext("thingClass"))
        hackable = capsule.find("comps/li[@Class='CompProperties_Hackable']")
        self.assertIsNotNone(hackable)
        self.assertGreater(float(hackable.findtext("defence")), 0)
        self.assertIsNone(capsule.find("designationCategory"), "the capsule is scenario-only and must not be buildable")

        source = self.source("Buildings", "Building_EWStasisCapsule.cs")
        self.assertIn(": Building_CryptosleepCasket, IHackable", source)
        # 骇入前锁死原版「打开」入口（FloatMenuOptionProvider_OpenThing 只认 CanOpen）。
        self.assertIn("public override bool CanOpen => Hacked && base.CanOpen;", source)
        self.assertIn("this.TryGetComp<CompHackable>()?.IsHacked == true", source)
        self.assertIn("public void OnHacked(Pawn hacker)", source)
        self.assertIn("public void OnLockedOut(Pawn pawn)", source)
        # 先转阵营再弹舱：弹出时的 SpawnSetup 走玩家阵营的现有链路。
        self.assertLess(source.index("pawn.SetFaction(Faction.OfPlayer)"), source.index("base.Open()"))
        self.assertIn("pawn.needs.energy.CurLevel = pawn.needs.energy.MaxLevel", source)
        # 2026-12-03 用户设计：骇开舱（幽灵苏醒）时才把穿梭机的自动加注打开——转移工作从此开始。
        self.assertIn("PowerUpScenarioShuttle();", source)
        self.assertLess(source.index("PowerUpScenarioShuttle();"), source.index("private void PowerUpScenarioShuttle"))
        self.assertIn("refuelable.allowAutoRefuel = true", source)
        self.assertIn("thing.SetFaction(Faction.OfPlayer)", source)  # 骇开舱时接管中立的穿梭机
        self.assertIn("capsule.Seal(occupant)", self.source("Scenario", "EWLeftBehindUtility.cs"))

    def test_left_behind_scenario_wires_map_site_and_capsule(self):
        # 剧本以 Odyssey 为前提（穿梭机）：MayRequire 写在 Def 根节点上，未启用时整条 Def 不加载。
        scenario_root = ET.parse(ROOT / "Defs" / "Scenario" / "EW_Scenario_LeftBehind.xml").getroot()
        scenario = scenario_root.find("ScenarioDef[defName='DMS_EW_Scenario_LeftBehind']")
        self.assertIsNotNone(scenario)
        self.assertEqual("Ludeon.RimWorld.Odyssey", scenario.get("MayRequire"))
        self.assertEqual("DMS_Colony", scenario.findtext("scenario/playerFaction/factionDef"))
        parts = {li.get("Class"): li for li in scenario.findall("scenario/parts/li")}
        self.assertEqual("DMS_EW_MapGenerator_LeftBehind", parts["ScenPart_ForcedMap"].findtext("mapGenerator"))
        self.assertEqual("Surface", parts["ScenPart_ForcedMap"].findtext("layerDef"))
        self.assertEqual("DMS_EW_ScenPart_LeftBehind", parts["DMS.ElectronicWarfare.Scenario.ScenPart_EWLeftBehind"].findtext("def"))
        self.assertIn("ScenPart_GameStartDialog", parts)
        self.assertNotIn("ScenPart_PlayerPawnsArriveMethod", parts)  # 到达方式由自定义部件负责（室内站位）
        self.assertNotIn("ScenPart_StartingResearch", parts)  # 用户决定：不给初始研究
        self.assertEqual(
            "DMS.ElectronicWarfare.Scenario.ScenPart_EWLeftBehind",
            scenario_root.findtext("ScenPartDef[defName='DMS_EW_ScenPart_LeftBehind']/scenPartClass"),
        )

        map_root = ET.parse(ROOT / "Defs" / "MapGeneration" / "EW_MapGeneration.xml").getroot()
        generator = map_root.find("MapGeneratorDef[defName='DMS_EW_MapGenerator_LeftBehind']")
        self.assertEqual("Base_Player", generator.get("ParentName"))
        self.assertEqual("true", generator.findtext("validScenarioMap"))
        self.assertEqual("DMS_EW_GenStep_LeftBehindBase", generator.findtext("genSteps/li"))

        # 基地按标签原样复用 DMS 前进基地；forcedFaction 不写就会回落到玩家派系。
        step = map_root.find("GenStepDef[defName='DMS_EW_GenStep_LeftBehindBase']/genStep")
        self.assertEqual("DMS.ElectronicWarfare.Scenario.GenStep_EWLeftBehindBase", step.get("Class"))
        self.assertEqual("DMS_OperationBase", step.findtext("useTag"))
        self.assertEqual("DMS_Legacy", step.findtext("forcedFaction"))
        self.assertEqual("0~0", step.findtext("randomOffset"), "the base must be centred for the local offsets")
        self.assertEqual("false", step.findtext("spawnDefenders"))  # 守军由子类按固定点数生成
        self.assertGreater(float(step.findtext("garrisonPoints")), 0)
        # 2026-12-02 第二次实机教训：驻巡半径 16 罩进东侧机库（其西面原本大半敞开），守军视线锁定
        # 未隐形的开局佣兵，一开场就围攻。巡逻圈收紧到够不着机库（基地中心到开局点约 17.5 格），
        # 刷新点另须避开开局站位（TryFindRandomCellNear 纯随机落点、不查墙与视线）。
        self.assertLessEqual(float(step.findtext("defendRadius")), 12)
        self.assertGreaterEqual(float(step.findtext("minDistanceFromStart")), 15)
        for field in ("hangarWallX", "hangarWallFromZ", "hangarWallToZ"):
            self.assertIsNotNone(step.find(field), field)  # 机库西墙补墙列
        self.assertLess(int(step.findtext("hangarWallFromZ")), int(step.findtext("hangarWallToZ")))
        self.assertEqual("DMS_SiteStruct", step.findtext("satelliteScatter/li/tag"))  # 中型废墟
        for field in ("shuttleCell", "capsuleCell", "startCell",
                      "roomScatterRadius", "chemfuelTotal", "steelTotal", "mealTotal", "componentTotal",
                      "steelPerPile", "componentPerPile",
                      "hangarMealPiles", "hangarMealPerPile", "minRoomCellCount"):
            self.assertIsNotNone(step.find(field), field)
        # 2026-12-09 用户定稿：钢铁 300（每堆 30）、零部件 20（每堆 5），固定堆大小轮转分房。
        self.assertEqual("300", step.findtext("steelTotal"))
        self.assertEqual("30", step.findtext("steelPerPile"))
        self.assertEqual("20", step.findtext("componentTotal"))
        self.assertEqual("5", step.findtext("componentPerPile"))
        # 2026-12-08 用户定稿：物资不再锚定停机坪/机库/仓库三处——锚点字段全部退场
        #（steelPerPile 除外：2026-12-09 起复用此名承载「固定堆大小」，见下方数值断言）。
        for gone in ("chemfuelCells", "steelCells", "mealCell", "shuttleMealCell", "componentCell",
                     "chemfuelPerPile", "mealPerPile", "supplyScatterRadius"):
            self.assertIsNone(step.find(gone), gone)
        self.assertGreater(len(step.findall("corpseCells/li")), 0, "teammate corpses")

        gen_step = self.source("Scenario", "GenStep_EWLeftBehindBase.cs")
        self.assertIn(": GenStep_FFFGarrisonedStructure", gen_step)
        # 源码侧必须用新名：基类有同名 float scatterRadius（默认 24，守军刷新圈在用），
        # XML 按名绑定，源码改回旧名会让 <roomScatterRadius> 绑空、房间内散布半径静默失效。
        self.assertIn("public int roomScatterRadius = 2;", gen_step)
        # 2026-12-08 用户定稿：布局自带的货运电梯（通往地下库的死井）换 DMS 后勤终端
        # （交互呼叫→货车浮上来送随机物资），物资按房间均分、机库保底食物。
        self.assertIn("ReplaceElevatorWithLogisticTerminal(map, inside);", gen_step)
        self.assertIn('b.def.defName == EWLeftBehindUtility.VaultElevatorDefName', gen_step)
        self.assertIn("EWLeftBehindUtility.LogisticTerminalDefName", gen_step)
        self.assertIn("SpreadSuppliesAcrossRooms(map, inside, hangarRect);", gen_step)
        self.assertIn("room.Cells.All(inside.Contains)", gen_step)  # 整房在基地内（连通外界的院落出局）
        self.assertIn("room.Cells.Any(hangarRect.Contains)", gen_step)  # 机库不参与均分
        self.assertIn("EWLeftBehindUtility.SpawnScatteredStacks(ThingDefOf.MealSurvivalPack, hangarMealPerPile, hangarMealPiles", gen_step)
        self.assertIn("DistributeAcrossRooms(ThingDefOf.Chemfuel, chemfuelTotal", gen_step)
        self.assertIn("base.Generate(map, parms)", gen_step)
        self.assertIn("if (!hasLastStructure)", gen_step)
        self.assertIn("MapGenerator.PlayerStartSpot = startPos;", gen_step)  # 原版出生点会避开已占用矩形
        self.assertIn("fuelled: false", gen_step)  # 空箱，必须加注
        # 机库西面补墙 + 保底门：开局点对守军必须是视线盲区；整列无门时要补门，不能把人封死。
        self.assertIn("SealHangarWestFace(map, origin);", gen_step)
        # 2026-12-03 用户定稿（纠正上一轮）：小屋不需要门——卷帘门全部拆除、原位换与周围相同的钢墙；
        # 整个小屋（含墙体与家什）转无派系中立。出路 = 认领（claimable 默认 true）+ 拆墙，时机由玩家掌握。
        self.assertIn("door.Destroy();\n            foreach (var cell in footprint)", gen_step)
        # 只拆卷帘门（Fortified 滚动门一系）；钢制人员门保留并随整屋转中立（玩家的正式出口）。
        self.assertIn("door is Fortified.Building_RollingDoor", gen_step)
        self.assertIn("ThingMaker.MakeThing(ThingDefOf.Wall, ThingDefOf.Steel)", gen_step)
        self.assertIn("edifice.SetFaction(null)", gen_step)
        self.assertNotIn("SetFaction(Faction.OfPlayer)", gen_step, "小屋是中立而非玩家所有")
        # 允许区域矩形含墙线（拆墙目标格不能被区域拦下）。
        self.assertIn("origin.x + hangarWallX, origin.z + hangarWallFromZ - 1", gen_step)
        # 穿梭机开局无派系中立（不是玩家资产、不挂自动加注需求），骇开舱时接管并打开。
        self.assertIn("refuelable.allowAutoRefuel = false", self.source("Scenario", "EWLeftBehindUtility.cs"))
        self.assertNotIn("shuttle.SetFaction(Faction.OfPlayer)", self.source("Scenario", "EWLeftBehindUtility.cs"))
        # 守军：刷新避开开局站位，巡逻半径用 defendRadius（照抄 Fortified 传参会把 defendRadius 传成
        # wanderRadius，巡逻范围落到默认 28，一圈罩回机库）。
        self.assertIn("c.DistanceTo(avoidStart) >= minDistanceFromStart", gen_step)
        self.assertIn("new LordJob_DefendPoint(center, null, defendRadius", gen_step)
        self.assertNotIn("new LordJob_DefendPoint(center, defendRadius", gen_step)
        # 2026-12-09 用户定稿（同日改稿）：固定哨位叠加在随机守军之上、出生点固定，
        # 行为并入驻巡组——守墓人出生在基地正中（驻巡圈圆心）。
        sentinel = step.find("fixedSentinels/li")
        self.assertIsNotNone(sentinel, "fixed sentinel entry")
        self.assertEqual("DMS_Mech_Gravekeeper", sentinel.findtext("kindDef"))
        self.assertEqual("(27,26)", sentinel.findtext("cell"))
        self.assertIsNone(sentinel.find("defendRadius"), "哨位不再有独立守点半径（已改驻巡）")
        self.assertIn("SpawnGarrison(map, startPos, SpawnFixedSentinels(map, inside, origin));", gen_step)
        # 哨位并入编组必须发生在随机守军刷点循环之后（否则哨位会被重新找点搬家）、建 Lord 之前。
        self.assertIn("pawns.AddRange(sentinels);", gen_step)
        self.assertLess(gen_step.index("pawns.AddRange(sentinels);"), gen_step.index("LordMaker.MakeNewLord"))
        self.assertNotIn("Gen.YieldSingle(pawn)", gen_step)  # 不再建独立哨位 Lord

        # GenerateIntoMap / PostMapGenerate 对之后生成的每张图都会调用，必须只处理开局图。
        part = self.source("Scenario", "ScenPart_EWLeftBehind.cs")
        # 2026-12-03 第五次实机教训：ScenPart 实例挂在 Def 上、整个进程会话只加载一次——同一会话
        # 开第二局会复用上一局的实例，任何实例状态都会污染下一局（上一局残留的 mapDone 让第二局
        # 封存舱/幽灵/佣兵全没生成）。部件必须彻底无状态：守卫只看实时条件，跨调用数据（机库矩形）
        # 存 MapComponent_EWLeftBehind。
        self.assertIn("if (Find.GameInitData == null || !map.IsStartingMap)", part)
        for banned in ("bool mapDone", "mapDone =", "mapDone ||", "bool started", "bool closed", "Scribe_Values.Look"):
            self.assertNotIn(banned, part, f"ScenPart 不得持有实例状态：{banned}")
        self.assertIn("MapComponent_EWLeftBehind>().hangarRect", part)
        self.assertIn("Current.ProgramState != ProgramState.Playing", part)
        self.assertIn("if (!map.IsStartingMap)", part)
        self.assertIn("EWLeftBehindUtility.Wound(pawn)", part)
        # 2026-12-02 首次实机教训：开局图必须先是玩家家园（GameComponent_Anomaly.StartedNewGame 与
        # HistoryAutoRecorder.Tick 都硬性假设开局存在 AnyPlayerHomeMap，开局即改挂据点会让后者每 tick
        # 报「空序列」）。改为全员离开时销毁定居点与地图（settlement.Destroy()，不留残迹）。
        self.assertNotIn("map.info.parent", part)
        self.assertNotIn("SiteMaker", part)
        tick_body = part.split("public override void Tick()", 1)[1].split("private static bool AnyPlayerPawnOnMap", 1)[0]
        self.assertIn("settlement.Destroy();", tick_body)
        self.assertIn("if (AnyPlayerPawnOnMap(map))", tick_body)
        self.assertIn("map.Parent is not Settlement settlement", tick_body)
        # 判定口径：场上 + 容器/背负中的玩家单位；幽灵按独立作战组件识别，封存中的无派系幽灵不算。
        self.assertIn("pawn.SpawnedOrAnyParentSpawned && IsPlayerUnit(pawn)", part)
        self.assertIn(
            "pawn.IsColonist || pawn.GetComp<CompEWIndependentAgent>() != null",
            part,
        )
        # 2026-12-02 第三次实机教训：未征召的开局佣兵会自己闲逛 / 接加注工作走出封闭机库撞上守军
        # （「门开了一下」）——开局把他限制在只覆盖机库内部的玩家允许区域里（原版逆重飞船开局同款
        # 手法）。MapGenerator 的变量在生成结束后即被 ClearWorkingData 清空，机库矩形必须在生成
        # 期间（GenerateIntoMap）存进实例字段，PostGameStart 才读得到。
        self.assertIn("HangarRectVar", self.source("Scenario", "EWLeftBehindUtility.cs"))
        self.assertIn("MapGenerator.SetVar(EWLeftBehindUtility.HangarRectVar", gen_step)
        self.assertIn(
            "MapComponent_EWLeftBehind>().hangarRect =\n            MapGenerator.GetVar<CellRect>(EWLeftBehindUtility.HangarRectVar);", part
        )
        self.assertIn("RestrictStartersToHangar(map.GetComponent<MapComponent_EWLeftBehind>().hangarRect);", part)
        restrict_body = part.split("private static void RestrictStartersToHangar", 1)[1]
        self.assertIn("TryMakeNewAllowed", restrict_body)
        self.assertIn(
            "foreach (var cell in rect.ClipInsideMap(map))\n        {\n            // 墙格也照划：区域既拦「站过去」也拦「对墙作业」，墙不在区域内的话拆墙出不去。\n            area[cell] = true;", 
            restrict_body,
        )
        self.assertIn("AreaRestrictionInPawnCurrentMap = area", restrict_body)
        self.assertIn("GetComp<CompEWIndependentAgent>() != null", restrict_body)  # 幽灵绝不能被限制
        self.assertIn('"DMS.EW.StarterConfined".Translate', restrict_body)  # 告知玩家如何解除
        for language in ("English", "ChineseSimplified"):
            keyed = ET.parse(ROOT / "Languages" / language / "Keyed" / "DMS-EW.xml")
            for key in ("DMS.EW.HangarAreaLabel", "DMS.EW.StarterConfined"):
                self.assertTrue(keyed.findtext(key), f"{language}: {key}")

        # 2026-12-19 修复：UnfogAround 必须沿非 MakeFog 格做有界 BFS 并顺带揭开 8 邻接 MakeFog 边界，
        # 防止穿梭机左侧门 (10,18) 与旁墙 (10,17) 被半径边缘孤立成永久迷雾，也避免穿透机库墙体。
        unfog_body = part.split("private static void UnfogAround", 1)[1]
        self.assertNotIn("GenRadial.RadialCellsAround", unfog_body)
        self.assertIn("edifice.def.MakeFog", unfog_body)
        self.assertIn("GenAdj.CardinalDirections", unfog_body)
        self.assertIn("GenAdj.AdjacentCells", unfog_body)

    def test_left_behind_starter_wound_is_a_fixed_two_day_cap(self):
        # 2026-12-02 用户反馈改版：随机 Crack/Bruise 叠加疼痛不可控（首次实机日志里 Katten 差点疼倒），
        # 改为固定 hediff——意识与移动上限各 50%、2 天（120000 ticks）消退、无疼痛不可治疗，必然不倒地。
        hediff = ET.parse(ROOT / "Defs" / "HediffDefs" / "EW_Scenario.xml").getroot().find(
            "HediffDef[defName='DMS_EW_H_GraveInjury']"
        )
        self.assertIsNotNone(hediff)
        self.assertEqual("HediffWithComps", hediff.findtext("hediffClass"))  # 带 comps 必须可 tick
        disappears = hediff.find("comps/li[@Class='HediffCompProperties_Disappears']")
        self.assertIsNotNone(disappears)
        self.assertEqual("120000", disappears.findtext("disappearsAfterTicks"))
        self.assertEqual("true", disappears.findtext("showRemainingTime"))
        caps = {li.findtext("capacity"): li.findtext("setMax") for li in hediff.findall("stages/li/capMods/li")}
        self.assertEqual({"Consciousness": "0.5", "Moving": "0.5"}, caps)
        # 固定压制型：不是伤口，不产生疼痛，也不需要倒地兜底。
        self.assertIsNone(hediff.find("injuryProps"))
        self.assertNotEqual("true", hediff.findtext("tendable"))
        self.assertIsNone(hediff.find("stages/li/painOffset"))

        utility = self.source("Scenario", "EWLeftBehindUtility.cs")
        self.assertIn('public const string GraveInjuryHediffDefName = "DMS_EW_H_GraveInjury";', utility)
        self.assertIn("HediffMaker.MakeHediff(def, pawn)", utility)
        self.assertIn("pawn.health.AddHediff(hediff)", utility)
        # 旧随机伤口模型（按名取原版伤口 + 倒地时撤伤兜底）应彻底移除；注释里的历史说明不算。
        for gone in ('GetNamedSilentFail("Crack")', 'GetNamedSilentFail("Bruise")', "RemoveHediff", "BodyPartDefOf.Leg"):
            self.assertNotIn(gone, utility, gone)

    def test_left_behind_def_references_resolve_inside_the_mod(self):
        def_names = set()
        for path in (ROOT / "Defs").rglob("*.xml"):
            for node in ET.parse(path).getroot().iter():
                if node.tag == "defName":
                    def_names.add(node.text)
        for def_name in (
            "DMS_EW_Scenario_LeftBehind",
            "DMS_EW_ScenPart_LeftBehind",
            "DMS_EW_MapGenerator_LeftBehind",
            "DMS_EW_GenStep_LeftBehindBase",
            "DMS_EW_StasisCapsule",
            "DMS_EW_Ability_Rescue",
            "DMS_EW_Rescue",
            "DMS_EW_H_GraveInjury",
        ):
            self.assertIn(def_name, def_names, def_name)

    def test_left_behind_text_has_english_and_chinese(self):
        zh = ROOT / "Languages" / "ChineseSimplified" / "DefInjected"
        expectations = {
            ("AbilityDef", "EW_Abilities.xml"): ("DMS_EW_Ability_Rescue.label", "DMS_EW_Ability_Rescue.description"),
            ("JobDef", "EW_Jobs.xml"): ("DMS_EW_Rescue.reportString",),
            ("ThingDef", "EW_Buildings.xml"): (
                "DMS_EW_StasisCapsule.label",
                "DMS_EW_StasisCapsule.description",
                "DMS_EW_StasisCapsule.comps.0.hackedMessage",
            ),
            ("ScenarioDef", "EW_Scenarios.xml"): (
                "DMS_EW_Scenario_LeftBehind.label",
                "DMS_EW_Scenario_LeftBehind.description",
                # 详情面板读 Scenario.description（由 def.description 在解析期拷贝），zh 必须单独给这条键。
                "DMS_EW_Scenario_LeftBehind.scenario.description",
                "DMS_EW_Scenario_LeftBehind.scenario.parts.GameStartDialog.text",
            ),
            ("ScenPartDef", "EW_ScenParts.xml"): ("DMS_EW_ScenPart_LeftBehind.label",),
        }
        for (folder, file_name), keys in expectations.items():
            root = ET.parse(zh / folder / file_name).getroot()
            for key in keys:
                self.assertTrue(root.findtext(key), f"{folder}/{file_name}: {key}")

        def keyed_keys(language):
            root = ET.parse(ROOT / "Languages" / language / "Keyed" / "DMS-EW.xml").getroot()
            return {node.tag for node in root if node.tag.startswith((
                "DMS.EW.Rescue", "DMS.EW.Stasis", "DMS.EW.DevLeftBehind", "DMS.EW.DevWounded", "DMS.EW.EscapeMapClosed",
            ))}

        self.assertEqual(9, len(keyed_keys("English")))
        self.assertEqual(keyed_keys("English"), keyed_keys("ChineseSimplified"))

    def test_system_crash_is_a_quiet_ranged_hack_with_four_hour_cooldown(self):
        # 2026-12-09 用户定稿：系统过载——冷却 4 小时（10000 ticks）、射程 22、LOS、
        # 前摇 2 秒（随瞄准系数缩短）、专属 JobDef（字段照抄原版 CastAbilityOnThing）进斗篷
        # 静默施放列表：走位/前摇/施放全程不破隐；仅征召状态显示（与光学迷彩/长跳同口径）。
        root = ET.parse(ROOT / "Defs" / "AbilityDefs" / "EW_GhostAbilities.xml")
        ability = root.find(".//AbilityDef[defName='DMS_EW_Ability_SystemCrash']")
        self.assertEqual("DMS_EW_SystemCrash", ability.findtext("jobDef"))
        self.assertEqual("10000", ability.findtext("cooldownTicksRange"))
        self.assertEqual("false", ability.findtext("displayGizmoWhileUndrafted"))
        verb = ability.find("verbProperties")
        self.assertEqual("2", verb.findtext("warmupTime"))
        self.assertEqual("22", verb.findtext("range"))
        self.assertEqual("true", verb.findtext("requireLineOfSight"))
        self.assertEqual("true", verb.findtext("targetParams/canTargetPawns"))

        jobs = ET.parse(ROOT / "Defs" / "JobDefs" / "EW_Jobs.xml")
        job = jobs.find("JobDef[defName='DMS_EW_SystemCrash']")
        self.assertEqual("JobDriver_CastAbility", job.findtext("driverClass"))
        self.assertEqual("false", job.findtext("casualInterruptible"))

        cloak = (ROOT / "Source" / "DMS.ElectronicWarfare" / "Comps" / "CompEWStealthCloak.cs").read_text()
        self.assertIn('"DMS_EW_SystemCrash"', cloak)

    def test_system_crash_hacked_implant_pins_efficiency_at_one_percent(self):
        # 瘫痪件：部位效率钉在 1%（不是 0%）——def 里的静态偏移（-100 钳 0）只是 Part 未就绪的兜底，
        # 实际偏移由 Hediff_EWHackedImplant 按该部位义体效率乘积动态算（0.01 − ∏partEfficiency）；
        # 20 秒（1200 ticks）后随 Disappears 消退，无血无痛。不得继承 ImplantHediffBase——
        # countsAsAddedPartOrImplant 须保持默认 false，否则会被选件逻辑与原版疾病规避误当义体。
        hediff = ET.parse(ROOT / "Defs" / "HediffDefs" / "EW_SystemCrash.xml").find("HediffDef")
        self.assertEqual("DMS.ElectronicWarfare.Hediffs.Hediff_EWHackedImplant", hediff.findtext("hediffClass"))
        disappears = hediff.find("comps/li[@Class='HediffCompProperties_Disappears']")
        self.assertEqual("1200", disappears.findtext("disappearsAfterTicks/min"))
        self.assertEqual("1200", disappears.findtext("disappearsAfterTicks/max"))
        self.assertEqual("true", disappears.findtext("showRemainingTime"))
        self.assertIsNone(hediff.get("ParentName"))
        self.assertIsNone(hediff.find("countsAsAddedPartOrImplant"))

        source = (ROOT / "Source" / "DMS.ElectronicWarfare" / "Hediffs" / "Hediff_EWHackedImplant.cs").read_text()
        self.assertIn("HediffWithComps", source)
        self.assertIn("TargetEfficiency = 0.01f", source)
        self.assertIn("TargetEfficiency - product", source)
        self.assertIn("is Hediff_AddedPart", source)

    def test_system_crash_carried_by_ghost_and_biosynthetic_brain(self):
        # 持有者：幽灵（PawnKindDef.abilities 生成时授予；旧存档由 CompEWIndependentAgent 回填）
        # 与生物合成脑携带者（HediffComp_EWAbilityGranter 运行时装/摘即时授予收回；
        # 旧存档读档对账走 GameComponent_EWSystemCrashSync.FinalizeInit——2026-12-09 实机教训：
        # tick 惰性补授在暂停状态下永远不触发，装脑殖民者拿不到技能）。
        ghost = ET.parse(ROOT / "Defs" / "ThingDefs_Race" / "EW_Ghost.xml")
        self.assertIn(
            "DMS_EW_Ability_SystemCrash",
            [li.text for li in ghost.findall(".//PawnKindDef/abilities/li")],
        )
        agent = (ROOT / "Source" / "DMS.ElectronicWarfare" / "Comps" / "CompEWIndependentAgent.cs").read_text()
        self.assertIn('GetNamedSilentFail("DMS_EW_Ability_SystemCrash")', agent)
        self.assertIn("EnsureSystemCrash();", agent)

        brain = ET.parse(ROOT / "Defs" / "ThingDefs_Misc" / "EW_BiosyntheticBrain.xml")
        granter = brain.find(
            ".//HediffDef/comps/li[@Class='DMS.ElectronicWarfare.Hediffs.HediffCompProperties_EWAbilityGranter']"
        )
        self.assertEqual("DMS_EW_Ability_SystemCrash", granter.findtext("abilityDef"))
        # comps 节点不得再整体挂 MayRequire：EBF 血量组件的条件下沉到单个 li，授予组件无条件加载。
        self.assertIsNone(brain.find(".//HediffDef/comps").get("MayRequire"))
        self.assertEqual(
            "V1024.EBFramework",
            brain.find(
                ".//HediffDef/comps/li[@Class='EBF.Hediffs.HediffCompProperties_MaxHPAdjust']"
            ).get("MayRequire"),
        )
        granter_src = (
            ROOT / "Source" / "DMS.ElectronicWarfare" / "Hediffs" / "HediffComp_EWAbilityGranter.cs"
        ).read_text()
        self.assertIn("GainAbility", granter_src)
        self.assertIn("RemoveAbility", granter_src)

        # 读档对账：FinalizeInit（暂停也执行）扫地图+世界单位，装脑补授、无脑收回（机械体豁免）。
        sync = (
            ROOT / "Source" / "DMS.ElectronicWarfare" / "Abilities" / "GameComponent_EWSystemCrashSync.cs"
        ).read_text()
        self.assertIn("public override void FinalizeInit()", sync)
        self.assertIn('GetNamedSilentFail("DMS_EW_BiosyntheticBrain")', sync)
        self.assertIn("tracker.GainAbility(abilityDef)", sync)
        self.assertIn("tracker.RemoveAbility(abilityDef)", sync)
        self.assertIn("!pawn.RaceProps.IsMechanoid", sync)
        self.assertIn("worldPawns.AllPawnsAlive", sync)

    def test_system_crash_targets_and_effects_contract(self):
        # 目标与效果：机械体 30 秒（1800 ticks）眩晕；血肉敌人的**全部**合法义体
        # （替换型 + 返还物品科技层 ≥ 工业，逐部位去重共享瘫痪件）瘫痪并立即点燃；仅敌对目标。
        source = (
            ROOT / "Source" / "DMS.ElectronicWarfare" / "Abilities" / "CompAbilityEffect_EWSystemCrash.cs"
        ).read_text()
        self.assertIn("StunTicks = 1800", source)
        self.assertIn("StunFor", source)
        self.assertIn("TryAttachFire", source)
        self.assertIn("TechLevel.Industrial", source)
        self.assertIn("HostileTo(caster)", source)
        self.assertIn("IsMechanoid", source)
        # 全件瘫痪：Apply 遍历全部合法义体、按部位去重；不得再残留单件选择/要害优先逻辑。
        self.assertIn("LegalImplants(victim).ToList()", source)
        self.assertIn("Select(h => h.Part).Distinct()", source)
        self.assertNotIn("PickImplant", source)
        self.assertNotIn("RandomElement", source)

    def test_turret_hijacker_contract(self):
        lances = ET.parse(ROOT / "Defs" / "ThingDefs_Apparel" / "EW_Lances.xml")
        item = lances.find("ThingDef[defName='DMS_EW_Lance_TurretHijacker']")
        self.assertIsNotNone(item)
        self.assertEqual("DMS_EW_LanceBase", item.get("ParentName"))
        groups = item.find("apparel/bodyPartGroups")
        self.assertIsNone(groups)
        self.assertEqual(
            "Things/Apparel/EW_Lance/Lance_TurretHijacker_Worn",
            item.findtext("apparel/wornGraphicPath"),
        )
        self.assertEqual("(0,0)", item.findtext("apparel/wornGraphicData/north/scale"))
        self.assertEqual("(0,0)", item.findtext("apparel/wornGraphicData/south/scale"))
        self.assertEqual(
            {"Plasteel": "50", "ComponentSpacer": "2"},
            {child.tag: child.text for child in item.find("costList")},
        )
        self.assertEqual("15000", item.findtext("statBases/WorkToMake"))

        verb = item.find("verbs/li")
        self.assertEqual("DMS.ElectronicWarfare.Verbs.Verb_UseEWTurretHijack", verb.findtext("verbClass"))
        self.assertEqual(45.0, float(verb.findtext("range")))
        self.assertEqual(4.0, float(verb.findtext("warmupTime")))
        self.assertEqual("true", verb.findtext("requireLineOfSight"))
        self.assertEqual("true", verb.findtext("targetParams/canTargetBuildings"))
        self.assertEqual("false", verb.findtext("targetParams/canTargetPawns"))

        reload_comp = item.find("comps/li[@Class='RimWorld.CompProperties_ApparelReloadable']")
        self.assertIsNotNone(reload_comp)
        self.assertEqual("1", reload_comp.findtext("maxCharges"))
        self.assertEqual("true", reload_comp.findtext("destroyOnEmpty"))

        research = ET.parse(ROOT / "Defs" / "ResearchProjectDefs" / "EW_Research.xml")
        unlocked = research.findall(".//ResearchProjectDef[defName='DMS_EW_AdvancedLances']/descriptionHyperlinks/*")
        self.assertIn("DMS_EW_Lance_TurretHijacker", [li.text for li in unlocked])

        jobs = ET.parse(ROOT / "Defs" / "JobDefs" / "EW_Jobs.xml")
        hijack_job = jobs.find("JobDef[defName='DMS_EW_UseTurretHijack']")
        self.assertIsNotNone(hijack_job)
        self.assertEqual(
            "DMS.ElectronicWarfare.Jobs.JobDriver_EWUseTurretHijack",
            hijack_job.findtext("driverClass"),
        )

        cloak = (ROOT / "Source" / "DMS.ElectronicWarfare" / "Comps" / "CompEWStealthCloak.cs").read_text()
        quiet = cloak.split("quietCastJobs = new List<string>", 1)[1].split("};", 1)[0]
        self.assertIn('"DMS_EW_UseTurretHijack"', quiet)

        verb_src = (ROOT / "Source" / "DMS.ElectronicWarfare" / "Verbs" / "Verb_UseEWTurretHijack.cs").read_text()
        for token in (
            "CompMannable",
            "IPawnCapacity",
            "IsEverThreat",
            "Notify_BuildingLost",
            "SetFaction",
            "ResetCurrentTarget",
            "WakeUp",
        ):
            self.assertIn(token, verb_src)

    def test_cloak_survives_ce_idle_jobs(self):
        # 2026-12-13 live-log diagnosis: under Combat Extended a drafted-idle cloak wearer
        # never reaches 100% because (a) the idle job handed out is vanilla 1.7's
        # Wait_MaintainPosture and (b) CE's BipodComp force-interrupts stationary weapon
        # holders with JobDef_SetUpBipod over and over. Contract:
        #   - Wait_MaintainPosture is whitelisted in C# (vanilla def, always present);
        #   - the CE-only bipod job rides the quietIdleJobs list (defName-resolved,
        #     silent-fail, default empty) injected by the CE-gated EW_CECompat patch;
        #   - the exemption is an early return placed before the job whitelist and stance
        #     checks, same as the quiet-hack/quiet-cast exemptions.
        source = ROOT / "Source" / "DMS.ElectronicWarfare"
        cloak = (source / "Comps" / "CompEWStealthCloak.cs").read_text()
        self.assertIn("public List<string> quietIdleJobs = new List<string>();", cloak)
        self.assertIn("DefDatabase<JobDef>.GetNamedSilentFail(defName)", cloak)
        self.assertRegex(cloak, r"if \(IsQuietIdleJob\(job\)\)\s*\{\s*return false;\s*\}")
        self.assertLess(cloak.index("IsQuietIdleJob(job)"), cloak.index("jobDef != JobDefOf.Goto"))
        self.assertLess(cloak.index("IsQuietIdleJob(job)"), cloak.index("stance is Stance_Warmup"))
        # The vanilla idle job must not depend on CE being loaded.
        self.assertIn("JobDefOf.Wait_MaintainPosture", cloak)

        # The bipod job is CE-gated: absent from the apparel def, present in EW_CECompat.
        apparel = ET.parse(ROOT / "Defs" / "ThingDefs_Apparel" / "EW_StealthCloak.xml")
        comp = apparel.find(".//ThingDef[defName='DMS_EW_Apparel_StealthCloak']/comps/li")
        self.assertIsNone(comp.find("quietIdleJobs"))
        ce_patch = ET.parse(ROOT / "Patches" / "EW_CECompat.xml")
        added = ce_patch.findall(".//li[@Class='PatchOperationAdd']/xpath")
        self.assertTrue(any("DMS_EW_Apparel_StealthCloak" in (x.text or "") for x in added))
        bipod = ce_patch.find(".//quietIdleJobs/li")
        self.assertIsNotNone(bipod)
        self.assertEqual("JobDef_SetUpBipod", bipod.text)
        # Whole block still gated on the CE find-mod wrapper (soft compat idles without CE).
        find_mods = [m.text for m in ce_patch.findall(".//mods/li")]
        self.assertIn("Combat Extended", find_mods)

    def test_ghost_self_repair_stays_vanilla(self):
        # 2026-12-13 (revert per user decision): the remote-driver swap for ghost self repair
        # (DMS_EW_RepairMechSelf) caused errors in live play, so the whole mechanism was
        # removed. Contract: no job def, no patch file, no translation key remain - ghost
        # self repair uses the vanilla RepairMech touch driver again (its WaitWith
        # self-target warning is cosmetic and was the original reason for the swap).
        job = ET.parse(ROOT / "Defs" / "JobDefs" / "EW_Jobs.xml")
        self.assertIsNone(job.find(".//JobDef[defName='DMS_EW_RepairMechSelf']"))

        patch_dir = ROOT / "Source" / "DMS.ElectronicWarfare" / "Patches"
        self.assertFalse((patch_dir / "Patch_EWGhostSelfRepair.cs").exists())
        leftovers = [p.name for p in patch_dir.glob("*.cs") if "GhostSelfRepair" in p.read_text(encoding="utf-8")]
        self.assertEqual([], leftovers)

        zh = ET.parse(ROOT / "Languages" / "ChineseSimplified" / "DefInjected" / "JobDef" / "EW_Jobs.xml")
        self.assertIsNone(zh.find("DMS_EW_RepairMechSelf.reportString"))

    def test_job_loop_guard_breaks_issue_fail_cycles(self):
        # 2026-12-13: four StackOverflow crashes + the 21:48 error storm. The 21:48 Player.log
        # printed the FULL managed cycle: vanilla JobDriver_RepairMech's toil finish action
        # ("interrupt the mech being repaired") re-calls EndCurrentJob - on ghost self repair
        # Mech == pawn, so it interrupts the very job that is mid-teardown:
        # b__10_3() -> EndCurrentJob -> CleanupCurrentJob -> JobDriver.Cleanup -> Toil.Cleanup
        # -> b__10_3() -> ... x ~200 (deeper levels NRE on the already-nulled job).
        # Only re-entrance for the same job may be suppressed. An immediate Equip job
        # started during teardown must be able to complete before the outer call returns.
        guard = (ROOT / "Source" / "DMS.ElectronicWarfare" / "Patches" / "Patch_EWJobLoopGuard.cs").read_text(encoding="utf-8")
        # Latch on EndCurrentJob: registration in the prefix, release in the finalizer.
        self.assertIn('(typeof(Pawn_JobTracker), "EndCurrentJob")', guard)
        self.assertIn("var key = (__instance, __instance.curJob.loadID)", guard)
        self.assertIn("if (!endingJobs.Add(key))", guard)
        self.assertIn("__state = default", guard)
        self.assertIn("__state = key", guard)
        self.assertIn("public static void Finalizer(", guard)
        self.assertIn("if (__state.tracker != null)", guard)
        self.assertIn("endingJobs.Remove(__state)", guard)
        self.assertIn("return false;", guard)
        # Thread-static latch storage (job logic is main-thread; ThreadStatic keeps mod threads apart).
        self.assertIn("[ThreadStatic]", guard)
        # Count-based backstop stays: CleanupCurrentJob counts, StartJob threshold break.
        self.assertIn('"CleanupCurrentJob"', guard)
        self.assertIn("nameof(Pawn_JobTracker.StartJob)", guard)
        self.assertNotIn('"TryFindAndStartJob"', guard)
        self.assertIn("public const int Threshold = 40", guard)
        self.assertIn("public const int CaptureAt = 30", guard)
        # The guard file must not name a vanilla EndCurrentJob parameter (the latch prefix
        # binds via __instance/__state only; naming `condition` couples us to the signature).
        self.assertNotIn("JobCondition condition)", guard)
        self.assertNotIn("JobCondition jobCondition)", guard)

    def test_ghost_default_work_mode_when_unoverseen(self):
        # 2026-12-13: user asked why the ghost never auto-repairs mechs. Chain: vanilla
        # WorkGiver_RepairMech (Smithing, mechanitor-only - both fine for the ghost) runs under
        # JobGiver_Work, which in the ghost's DMS_HumanlikeMech think tree sits inside
        # ThinkNode_ConditionalWorkMode(Work); Satisfied's third gate is GetOverseer() != null,
        # and the ghost is by design an overseer-less independent unit - so the whole Work
        # subtree was skipped and the ghost did NO auto work at all. 23:25 session follow-up:
        # once the user CONTROLLED a ghost, vanilla Satisfied's
        # `overseer.mechanitor.GetControlGroup(pawn).WorkMode` NRE'd on a desynced relation
        # (relation present, control group does not contain the pawn). Contract: the patch takes
        # over the node's evaluation for ghosts entirely (never runs the original) -
        # control-group mode when held, otherwise default Work (independent OR desynced).
        mode = (ROOT / "Source" / "DMS.ElectronicWarfare" / "Patches" / "Patch_EWGhostDefaultWorkMode.cs").read_text(encoding="utf-8")
        self.assertIn('(typeof(ThinkNode_ConditionalWorkMode), "Satisfied")', mode)
        self.assertIn("MechWorkModeDef ___workMode", mode)
        self.assertIn("!= CompEWStealthCloak.GhostDefName", mode)
        # Null-safe group lookup (no bare dereference), explicit-mode branch, self work-mode fallback.
        self.assertIn("overseer?.mechanitor?.GetControlGroup(pawn)", mode)
        self.assertIn("group.WorkMode == ___workMode", mode)
        self.assertIn("pawn.GetComp<CompEWIndependentAgent>()?.SelfWorkMode ?? MechWorkModeDefOf.Work", mode)
        self.assertIn("___workMode == selfMode", mode)
        # The original method must never run for ghosts (its dereference is the NRE source):
        # the ONLY `return true` is the non-ghost defName early-out; every ghost path lands
        # on the final `return false`.
        self.assertIn("return false;", mode)
        self.assertEqual(1, mode.count("return true;"), "only the defName early-out may pass through")

        # 2026-12-19: restore compact recharge-threshold + self work-mode gizmo on CompEWIndependentAgent
        # and hook JobGiver_GetEnergy + MechanitorUtility.GetMechWorkMode so independent ghosts default
        # to 5%-100% instead of vanilla's 100% fallback when unoverseen.
        agent = (ROOT / "Source" / "DMS.ElectronicWarfare" / "Comps" / "CompEWIndependentAgent.cs").read_text(encoding="utf-8")
        self.assertIn("ewSelfWorkMode", agent)
        self.assertIn("ewRechargeThresholds", agent)
        self.assertIn("MechanitorControlGroup.DefaultMechRechargeThresholds", agent)
        self.assertIn("yield return new Gizmo_EWIndependentMechControl(this);", agent)
        self.assertIn("pawn.GetMechControlGroup() == null", agent)

        gizmo = (ROOT / "Source" / "DMS.ElectronicWarfare" / "UI" / "Gizmo_EWIndependentMechControl.cs").read_text(encoding="utf-8")
        for needle in (
            "UI/Icons/MechRechargeSettings",
            "new Dialog_EWMechRechargeSettings(agent)",
            "MechWorkModeDefOf.Escort",
            '"MechRechargeSettingsTitle"',
            '"CurrentMechWorkMode"',
        ):
            self.assertIn(needle, gizmo)

        energy = (ROOT / "Source" / "DMS.ElectronicWarfare" / "Patches" / "Patch_EWIndependentAgentEnergy.cs").read_text(encoding="utf-8")
        for needle in (
            "nameof(JobGiver_GetEnergy.GetMinAutorechargeThreshold)",
            "nameof(JobGiver_GetEnergy.GetMaxRechargeLimit)",
            "nameof(MechanitorUtility.GetMechWorkMode)",
            "ignoreGroupChargeLimits",
        ):
            self.assertIn(needle, energy)

    def test_ghost_is_repairable_target(self):
        # 2026-12-13: the ghost def was missing CompProperties_MechRepairable, so
        # MechRepairUtility.CanRepair(ghost) was always false - nobody could auto-repair
        # the ghost (WorkGiver_RepairMech / Fortified JobGiver_RepairSelf both gate on it).
        # DMS core's own mech defs all carry the comp; the ghost def simply omitted it.
        ghost = ET.parse(ROOT / "Defs" / "ThingDefs_Race" / "EW_Ghost.xml")
        comps = ghost.find(".//ThingDef[defName='DMS_Mech_Ghost']/comps")
        classes = [li.get("Class") for li in comps.findall("li")]
        self.assertIn("CompProperties_MechRepairable", classes)

    def test_ghost_not_conversant(self):
        # 2026-12-13: RecreationalSexWithEuterpe's FindConversationPartner scans
        # FreeColonistsSpawned (the ghost is in there via colonist parity), so human
        # colonists picked the ghost as a SEX_StartConversation partner and the driver
        # NRE'd on the mech (toil OOB churn). Contract: CanConverseWith postfix flips
        # to false when either side is the ghost; soft dependency on the mod assembly.
        conv = (ROOT / "Source" / "DMS.ElectronicWarfare" / "Patches" / "Patch_EWGhostNotConversant.cs").read_text(encoding="utf-8")
        self.assertIn('AccessTools.TypeByName("RecreationalSexWithEuterpe.SocialUtilities")', conv)
        self.assertIn('"CanConverseWith", new[] { typeof(Pawn), typeof(Pawn) }', conv)
        self.assertIn("private static bool Prepare()", conv)
        self.assertIn("return TargetMethod() != null;", conv)
        # Both directions blocked (target side is the live fix; initiator side is belt-and-braces).
        self.assertIn("IsGhost(initiator) || IsGhost(recipient)", conv)
        self.assertIn("__result = false", conv)
        # Early-out on already-false results (do not flip false -> true paths).
        self.assertIn("if (!__result)", conv)

    def test_mech_repair_giver_allows_mech_mechanitors(self):
        # 2026-12-13 (final gate of "ghost won't auto-repair mechs"): vanilla
        # WorkGiverDef.RepairMech sets canBeDoneByMechs=false - its designers assumed the
        # repairer is a HUMAN mechanitor, so JobGiver_Work.PawnCanUseWorkGiver filters out
        # every mech (the ghost included) even with Smithing priority, the think-tree work
        # gate and the target-side comp+autoRepair all in place. The flip is scoped by the
        # giver's own ShouldSkip (mechinitors only): among mechs only ghost mechinitors
        # (and other mods' mech mechinitors, equally correct) can ever see it.
        patch = ET.parse(ROOT / "Patches" / "EW_MechRepairGiver.xml")
        ops = patch.findall(".//Operation")
        self.assertEqual(1, len(ops))
        op = ops[0]
        self.assertEqual("PatchOperationReplace", op.get("Class"))
        self.assertEqual("Always", op.findtext("success"))
        self.assertEqual('Defs/WorkGiverDef[defName="RepairMech"]/canBeDoneByMechs', op.findtext("xpath"))
        self.assertEqual("true", op.findtext("value/canBeDoneByMechs"))
        # xpath simulation against the vanilla def (lxml, wrapper root = RimWorld virtual Defs).
        from lxml import etree as LET
        vanilla = LET.fromstring(
            '<Defs><WorkGiverDef><defName>RepairMech</defName>'
            '<canBeDoneByMechs>false</canBeDoneByMechs></WorkGiverDef></Defs>')
        wrapper = LET.fromstring('<root/>')
        wrapper.append(vanilla)
        hits = wrapper.xpath('Defs/WorkGiverDef[defName="RepairMech"]/canBeDoneByMechs')
        self.assertEqual(1, len(hits))
        self.assertEqual("false", hits[0].text)
        # Mutation check: a defName typo must yield zero matches (patch would idle, not
        # corrupt an unrelated def).
        self.assertEqual(0, len(wrapper.xpath('Defs/WorkGiverDef[defName="RepairMechX"]/canBeDoneByMechs')))

    def test_ghost_ce_race_data_follows_lady_baseline(self):
        # 2026-12-13 (user-directed): the ghost had no CE race data of its own. What the
        # BaseAutomatroidRace CE layer already gives via inheritance (smoke sensitivity,
        # CompAmmoGiver/CompProperties_MechAmmo, sight-sensor partial armor) stays; what
        # Lady additionally gets per-race is mirrored here, CE-gated:
        #   - tools converted to CombatExtended.ToolCE (CE melee AP system only reads ToolCE;
        #     ghost's own power/cooldown/stun kept, blunt AP 1.5 interpolated on DMS's ladder:
        #     Lady fist 3->0.873, Ronin fist 10->1.688);
        #   - PawnKindDef LoadoutPropertiesExtension magazine baseline 4-6 (Lady's values);
        #   - ITab_Pawn_Gear swapped for CE's inventory tab (DMS base layer's Lady/Gladiator
        #     treatment).
        ce_patch = ET.parse(ROOT / "Patches" / "EW_CECompat.xml")
        ops = ce_patch.findall(".//operations/li")
        kinds = [(op.get("Class"), op.findtext("xpath")) for op in ops]
        self.assertIn(("PatchOperationReplace", 'Defs/ThingDef[defName="DMS_Mech_Ghost"]/tools'), kinds)
        self.assertIn(("PatchOperationAddModExtension", 'Defs/PawnKindDef[defName="DMS_Mech_Ghost"]'), kinds)
        self.assertIn(("PatchOperationAdd", 'Defs/ThingDef[defName="DMS_Mech_Ghost"]/statBases'), kinds)
        self.assertIn(("PatchOperationReplace", 'Defs/ThingDef[defName="DMS_Mech_Ghost"]/inspectorTabs/li[.="ITab_Pawn_Gear"]'), kinds)
        # Whole block still gated on the CE find-mod wrapper (soft compat idles without CE).
        self.assertIn("Combat Extended", [m.text for m in ce_patch.findall(".//mods/li")])
        # ToolCE conversion: ghost's own stats preserved plus the CE-specific fields.
        from lxml import etree as LET
        tree = LET.parse(str(ROOT / "Patches" / "EW_CECompat.xml"))
        tool_ops = [op for op in tree.xpath("//operations/li")
                    if op.findtext("xpath") == 'Defs/ThingDef[defName="DMS_Mech_Ghost"]/tools']
        self.assertEqual(1, len(tool_ops))
        body = LET.tostring(tool_ops[0].find("value/tools"), encoding="unicode")
        self.assertIn('CombatExtended.ToolCE', body)
        self.assertIn("<power>8.2</power>", body)
        self.assertIn("<amount>14</amount>", body)
        self.assertIn("<armorPenetrationBlunt>1.5</armorPenetrationBlunt>", body)
        self.assertIn("<alwaysTreatAsWeapon>true</alwaysTreatAsWeapon>", body)
        self.assertEqual(2, body.count("armorPenetrationBlunt>1.5"))
        # Magazine baseline mirrors Lady's 4-6.
        ext_ops = [op for op in tree.xpath("//operations/li")
                   if op.findtext("xpath") == 'Defs/PawnKindDef[defName="DMS_Mech_Ghost"]']
        self.assertEqual(1, len(ext_ops))
        self.assertEqual("4", ext_ops[0].findtext("value/li/primaryMagazineCount/min"))
        self.assertEqual("6", ext_ops[0].findtext("value/li/primaryMagazineCount/max"))
        # CE statBases mirror Lady's 9 stats from DMS Core 1.7/CE/Patches/Pawns/Synthroid.xml.
        stat_ops = [op for op in tree.xpath("//operations/li")
                    if op.get("Class") == "PatchOperationAdd"
                    and op.findtext("xpath") == 'Defs/ThingDef[defName="DMS_Mech_Ghost"]/statBases']
        self.assertEqual(1, len(stat_ops))
        added_stats = {child.tag: child.text for child in stat_ops[0].find("value")}
        self.assertEqual(
            {
                "CarryWeight": "40",
                "CarryBulk": "40",
                "AimingAccuracy": "1.35",
                "ShootingAccuracyPawn": "2",
                "MeleeDodgeChance": "0.3",
                "MeleeCritChance": "0.25",
                "MeleeParryChance": "0.11",
                "MaxHitPoints": "200",
                "NightVisionEfficiency": "0.85",
            },
            added_stats,
        )
        # 2026-12-20 fix: add RacePropertiesExtensionCE (Humanoid, vertScale 1.15) aligned with Lady
        # so CE GetCollisionBodyFactors does not emit "BodyType Undefined" when Ghost is non-standing.
        shape_ops = [op for op in tree.xpath("//operations/li")
                     if op.get("Class") == "PatchOperationAddModExtension"
                     and op.findtext("xpath") == 'Defs/ThingDef[defName="DMS_Mech_Ghost"]']
        self.assertEqual(1, len(shape_ops))
        shape_ext = shape_ops[0].find("value/li[@Class='CombatExtended.RacePropertiesExtensionCE']")
        self.assertIsNotNone(shape_ext)
        self.assertEqual("Humanoid", shape_ext.findtext("bodyShape"))
        self.assertEqual("1.15", shape_ext.findtext("vertScale"))
        # xpath simulation: the ghost def really carries the nodes being replaced/augmented.
        ghost = LET.parse(str(ROOT / "Defs" / "ThingDefs_Race" / "EW_Ghost.xml"))
        wrapper = LET.fromstring("<root/>")
        wrapper.append(ghost.getroot())
        self.assertEqual(1, len(wrapper.xpath('Defs/ThingDef[defName="DMS_Mech_Ghost"]/tools')))
        self.assertEqual(1, len(wrapper.xpath('Defs/ThingDef[defName="DMS_Mech_Ghost"]/statBases')))
        self.assertEqual(1, len(wrapper.xpath('Defs/ThingDef[defName="DMS_Mech_Ghost"]/inspectorTabs/li[.="ITab_Pawn_Gear"]')))
        self.assertEqual(1, len(wrapper.xpath('Defs/PawnKindDef[defName="DMS_Mech_Ghost"]')))

    def test_ghost_not_sidearm_carrier(self):
        # 2026-12-13 (root fix for the four StackOverflow crashes): SimpleSidearms' carrier
        # check is `pawn != null && pawn.RaceProps.Humanlike` - it admits the ghost ONLY
        # because the ghost is Humanlike for colonist parity. Every SimpleSidearms toil hook
        # (Toil ctor + ToilMaker.MakeToil postfix -> CheckForTools pre-init tool-swap and
        # finish bookkeeping) keys off it, and the crash stack's deepest leaf is exactly this
        # check reading RaceProps.Humanlike. A mech with built-in weapons is not a sidearms
        # carrier: prefix short-circuit returns false for the ghost, skipping the original
        # entirely. Soft dependency: patch only applies when SimpleSidearms is loaded.
        carrier = (ROOT / "Source" / "DMS.ElectronicWarfare" / "Patches" / "Patch_EWGhostNotSidearmCarrier.cs").read_text(encoding="utf-8")
        self.assertIn('AccessTools.TypeByName("PeteTimesSix.SimpleSidearms.Extensions")', carrier)
        self.assertIn('"IsValidSidearmsCarrier", new[] { typeof(Pawn) }', carrier)
        # Soft-dependency contract: Prepare gates on TargetMethod resolving (absent mod => skip).
        self.assertIn("private static bool Prepare()", carrier)
        self.assertIn("return TargetMethod() != null;", carrier)
        # Prefix short-circuit for the ghost only; everyone else passes through untouched.
        self.assertIn("!= CompEWStealthCloak.GhostDefName", carrier)
        self.assertIn("__result = false", carrier)
        self.assertIn("return false;", carrier)
        # Must NOT block other HumanlikeMechs (Fortified's own pawns are that mod's domain).
        self.assertNotIn("HumanlikeMech", carrier)
        # Mutation check: the gate must actually be a defName comparison, not a blanket false.
        mutated = carrier.replace("!= CompEWStealthCloak.GhostDefName", "== CompEWStealthCloak.GhostDefName")
        self.assertNotEqual(mutated, carrier)

    def test_drone_fog_reveal_and_impassable_terrain_option_a_contract(self):
        beacon_src = (
            ROOT / "Source" / "DMS.ElectronicWarfare" / "Comps" / "CompEWDroneBeacon.cs"
        ).read_text(encoding="utf-8")
        self.assertIn("public static bool IsPassableCell(Map map, IntVec3 cell)", beacon_src)
        self.assertIn("cell.WalkableByNormal(map)", beacon_src)
        self.assertIn("public static bool IsValidTargetingCell(Map map, IntVec3 cell)", beacon_src)
        self.assertIn("if (cell.Fogged(map))", beacon_src)
        self.assertIn("return IsPassableCell(map, cell);", beacon_src)
        self.assertIn("public static bool TryFindNearestValidLandingCell(Map map, IntVec3 target, IntVec3 origin, out IntVec3 result)", beacon_src)
        self.assertIn("GenRadial.RadialCellsAround(target, searchRadius, useCenter: false)", beacon_src)
        self.assertIn("if (!candidate.InBounds(map) || candidate.Fogged(map))", beacon_src)
        self.assertIn("&& IsValidTargetingCell(parent.Map, cell);", beacon_src)

        verb_src = (
            ROOT / "Source" / "DMS.ElectronicWarfare" / "Verbs" / "Verb_LaunchEWBeacon.cs"
        ).read_text(encoding="utf-8")
        self.assertIn("override bool CanHitTargetFrom(IntVec3 root, LocalTargetInfo targ)", verb_src)
        self.assertIn("override bool ValidateTarget(LocalTargetInfo target, bool showMessages = true)", verb_src)
        self.assertIn("CompEWDroneBeacon.IsValidTargetingCell(caster?.Map, targ.Cell)", verb_src)
        self.assertIn("!CompEWDroneBeacon.IsValidTargetingCell(map, target.Cell)", verb_src)
        self.assertIn("!CompEWDroneBeacon.IsValidTargetingCell(map, cell)", verb_src)

        flyer_src = (
            ROOT / "Source" / "DMS.ElectronicWarfare" / "Flight" / "EWDroneFlyer.cs"
        ).read_text(encoding="utf-8")
        impassable_idx = flyer_src.index("if (!CompEWDroneBeacon.IsPassableCell(map, landing))")
        fallback_idx = flyer_src.index("CompEWDroneBeacon.TryFindNearestValidLandingCell(map, landing, origin, out var fallbackCell)")
        reveal_idx = flyer_src.index("RevealFogIfNeeded(map, landing, faction);")
        detonate_idx = flyer_src.index("DetonateElectroFearPulse(map, landing, faction, beaconProps);")
        spawn_call_idx = flyer_src.index("SpawnBeaconAt(map, droneThingDef, faction, landing);")
        self.assertLess(impassable_idx, fallback_idx)
        self.assertLess(fallback_idx, reveal_idx)
        self.assertLess(reveal_idx, detonate_idx)
        self.assertLess(detonate_idx, spawn_call_idx)
        self.assertIn("DMS.EW.DroneLandingDiverted", flyer_src)
        self.assertIn("faction != Faction.OfPlayer || map.fogGrid == null || !cell.Fogged(map)", flyer_src)
        self.assertIn("map.fogGrid.FloodUnfogAdjacent(cell, sendLetters: false);", flyer_src)
        self.assertIn("FloodFillerFog.FloodUnfog(cell, map);", flyer_src)

        for language in ("ChineseSimplified", "English"):
            keyed = ET.parse(ROOT / "Languages" / language / "Keyed" / "DMS-EW.xml").getroot()
            for key in (
                "DMS.EW.DroneCellImpassable",
                "DMS.EW.DroneLandingBlocked",
                "DMS.EW.DroneLandingDiverted",
            ):
                node = keyed.find(key)
                self.assertIsNotNone(node, f"{language}: missing {key}")
                self.assertTrue((node.text or "").strip(), f"{language}: empty {key}")

    def test_stealth_cloak_belongs_to_apparel_category_so_outfits_allow_it(self):
        cloak_doc = ET.parse(ROOT / "Defs" / "ThingDefs_Apparel" / "EW_StealthCloak.xml")
        cloak = cloak_doc.find("ThingDef[defName='DMS_EW_Apparel_StealthCloak']")
        self.assertIsNotNone(cloak)
        self.assertIn(
            "ApparelArmor",
            [li.text for li in cloak.findall("thingCategories/li")],
        )
        self.assertIn(
            "Soldier",
            [li.text for li in cloak.findall("apparel/defaultOutfitTags/li")],
        )

        valid_categories = {
            "Apparel",
            "ApparelArmor",
            "ApparelUtility",
            "ApparelMisc",
            "ApparelNoble",
            "Headgear",
            "ArmorHeadgear",
        }
        for path in sorted((ROOT / "Defs" / "ThingDefs_Apparel").glob("*.xml")):
            defs = ET.parse(path).getroot().findall("ThingDef")
            abstracts = {
                td.get("Name"): td for td in defs if td.get("Name")
            }
            for td in defs:
                if td.get("Abstract") == "True":
                    continue
                def_name = td.findtext("defName", path.name)
                cats = [li.text for li in td.findall("thingCategories/li")]
                parent_name = td.get("ParentName")
                while not cats and parent_name in abstracts:
                    parent = abstracts[parent_name]
                    cats = [li.text for li in parent.findall("thingCategories/li")]
                    parent_name = parent.get("ParentName")
                self.assertTrue(
                    any(cat in valid_categories for cat in cats),
                    f"{path.name}: {def_name} lacks an Apparel thingCategory ({cats})",
                )

    def test_workshop_update_notes_feature_contract(self):
        # About.xml must declare a non-empty <modVersion> so version comparisons work offline.
        about_root = ET.parse(ROOT / "About" / "About.xml").getroot()
        mod_version = (about_root.findtext("modVersion") or "").strip()
        self.assertTrue(mod_version, "About.xml must declare a non-empty <modVersion>")

        # Defs/Misc/EW_UpdateNotes.xml must include an entry matching <modVersion> and obey Def.ConfigErrors rules.
        notes_path = ROOT / "Defs" / "Misc" / "EW_UpdateNotes.xml"
        self.assertTrue(notes_path.is_file(), notes_path)
        note_defs = ET.parse(notes_path).getroot().findall("DMS.ElectronicWarfare.EWUpdateNoteDef")
        self.assertGreaterEqual(len(note_defs), 1)
        def_names = []
        versions = set()
        for note in note_defs:
            def_name = (note.findtext("defName") or "").strip()
            version = (note.findtext("version") or "").strip()
            label = note.findtext("label") or ""
            description = note.findtext("description") or ""
            self.assertTrue(def_name, "EWUpdateNoteDef lacks defName")
            self.assertTrue(version, f"{def_name} lacks version")
            self.assertTrue(label, f"{def_name} lacks label")
            self.assertFalse(
                any(ch in label for ch in "[]{}"),
                f"{def_name} label contains disallowed characters: {label}",
            )
            self.assertTrue(description, f"{def_name} lacks description")
            self.assertEqual(
                description,
                description.strip(),
                f"{def_name} description must not have leading/trailing whitespace",
            )
            def_names.append(def_name)
            versions.add(version)
        self.assertIn(
            mod_version,
            versions,
            f"EW_UpdateNotes.xml has no entry matching About.xml modVersion={mod_version}",
        )

        # Simplified Chinese DefInjected must translate label & description for every update note Def.
        zh_notes_path = (
            ROOT
            / "Languages"
            / "ChineseSimplified"
            / "DefInjected"
            / "DMS.ElectronicWarfare.EWUpdateNoteDef"
            / "EW_UpdateNotes.xml"
        )
        self.assertTrue(zh_notes_path.is_file(), zh_notes_path)
        zh_nodes = {el.tag: (el.text or "") for el in ET.parse(zh_notes_path).getroot()}
        for def_name in def_names:
            for field in ("label", "description"):
                key = f"{def_name}.{field}"
                self.assertIn(key, zh_nodes, f"Missing zh translation: {key}")
                self.assertTrue(zh_nodes[key], f"Empty zh translation: {key}")
                self.assertEqual(
                    zh_nodes[key],
                    zh_nodes[key].strip(),
                    f"zh translation {key} must not have leading/trailing whitespace",
                )

        # Keyed translations for Settings* and UpdateNotes* must exist in both languages.
        en_keys = {el.tag for el in ET.parse(ROOT / "Languages" / "English" / "Keyed" / "DMS-EW.xml").getroot()}
        zh_keys = {
            el.tag for el in ET.parse(ROOT / "Languages" / "ChineseSimplified" / "Keyed" / "DMS-EW.xml").getroot()
        }
        expected_prefixes = ("DMS.EW.Settings", "DMS.EW.UpdateNotes")
        en_scoped = {k for k in en_keys if k.startswith(expected_prefixes)}
        zh_scoped = {k for k in zh_keys if k.startswith(expected_prefixes)}
        self.assertGreaterEqual(len(en_scoped), 15)
        self.assertEqual(en_scoped, zh_scoped)

        # C# contracts: default auto-show true, Main Menu entry postfix, settings hooks, no Steamworks DLL ref.
        src_root = ROOT / "Source" / "DMS.ElectronicWarfare"
        settings_cs = (src_root / "ElectronicWarfareSettings.cs").read_text(encoding="utf-8")
        self.assertIn("public bool showUpdateNotesOnNewVersion = true;", settings_cs)
        self.assertIn("lastSeenUpdateVersion", settings_cs)

        mod_cs = (src_root / "Mod.cs").read_text(encoding="utf-8")
        self.assertIn("GetSettings<ElectronicWarfareSettings>()", mod_cs)
        self.assertIn("override string SettingsCategory()", mod_cs)
        self.assertIn("override void DoSettingsWindowContents(", mod_cs)

        patch_cs = (src_root / "Patches" / "Patch_EWUpdateNotesOnEntry.cs").read_text(encoding="utf-8")
        self.assertIn("typeof(UIRoot_Entry), nameof(UIRoot_Entry.Init)", patch_cs)
        self.assertIn("[HarmonyPostfix]", patch_cs)
        self.assertIn("EWUpdateNotesUtility.TryShowOnEntry()", patch_cs)

        util_cs = (src_root / "UpdateNotes" / "EWUpdateNotesUtility.cs").read_text(encoding="utf-8")
        self.assertIn("checkedThisSession", util_cs)
        self.assertIn("WriteSettings()", util_cs)
        self.assertIn("MarkCurrentVersionSeen()", util_cs)

        dialog_cs = (src_root / "UpdateNotes" / "Dialog_EWUpdateNotes.cs").read_text(encoding="utf-8")
        self.assertIn("class Dialog_EWUpdateNotes : Window", dialog_cs)
        self.assertIn("SteamUtility.OpenUrl(", dialog_cs)
        self.assertIn("WriteSettings()", dialog_cs)

        csproj = (src_root / "DMS.ElectronicWarfare.csproj").read_text(encoding="utf-8").lower()
        self.assertNotIn("steamworks", csproj)

    def test_ghost_home_pickup_uses_the_vanilla_menu_only_without_ce(self):
        source = (ROOT / "Source/DMS.ElectronicWarfare/Patches/Patch_EWGhostItems.cs").read_text()
        pickup = source.split("[HarmonyPatch(typeof(CompUsable)", 1)[0]
        for method in ("CanPickUp", "GetMaxAllowedToPickUp"):
            self.assertIn(f"nameof(PawnUtility.{method}), new[] {{ typeof(Pawn), typeof(ThingDef) }}", pickup)
        self.assertIn("CompEWIndependentAgent.IsPlayerGhost(pawn)", pickup)
        self.assertIn("pawn.Map?.IsPlayerHome == true", pickup)
        self.assertIn("orderedTakeGroup: null", pickup)
        self.assertIn('GetActiveModWithIdentifier("ceteam.combatextended", ignorePostfix: true) == null', pickup)
        self.assertNotIn("new FloatMenuOption", pickup)

    def test_ghost_item_use_preserves_vanilla_and_fortified_conditions(self):
        source = (ROOT / "Source/DMS.ElectronicWarfare/Patches/Patch_EWGhostItems.cs").read_text()
        use = source.split("internal static class Patch_EWGhostItemUse", 1)[1].split(
            "[HarmonyPatch(typeof(Fortified.JobDriver_ApplyModification)", 1)[0]
        self.assertIn("nameof(RaceProperties.IsFlesh)", use)
        self.assertIn("IsFleshOrDeployableUser", use)
        self.assertIn("allowed ||", use)
        self.assertIn("ThingCategory.Item", use)
        self.assertIn("CompEWIndependentAgent.IsPlayerGhost(pawn)", use)
        self.assertNotIn("__result", use)
        self.assertNotIn("DMS_DataCache", source)
        self.assertNotIn("DMSSR_CascadeDock", source)
        self.assertIn("__instance.job.targetA.Thing == pawn", source)
        self.assertIn("nameof(Toils_General.WaitWith)", source)
        self.assertNotIn("defaultDuration =", source)

    def test_parity_ghost_deduplicates_fortified_and_custom_float_menus(self):
        patch_path = (
            ROOT
            / "Source"
            / "DMS.ElectronicWarfare"
            / "Patches"
            / "Patch_FortifiedWeaponUsableParityDedup.cs"
        )
        self.assertTrue(patch_path.is_file(), patch_path)
        patch = patch_path.read_text(encoding="utf-8")
        self.assertIn("typeof(Fortified.FloatMenuOptionProvider_WeaponUsable)", patch)
        self.assertIn("nameof(Fortified.FloatMenuOptionProvider_WeaponUsable.GetOptionsFor)", patch)
        self.assertIn("new[] { typeof(Thing), typeof(FloatMenuContext) }", patch)
        self.assertIn("GameComponent_EWColonistParity.IsParityPawn(pawn)", patch)
        self.assertIn("TryMakeFloatMenuForDeployable", patch)
        patch_code = "\n".join(
            line for line in patch.splitlines() if not line.lstrip().startswith("//")
        )
        for forbidden in (
            "FFF.TakeToInventory",
            "TryMakeFloatMenuForWeapon",
            "TryMakeFloatMenuForApparel",
            "OrderManThing",
        ):
            self.assertNotIn(forbidden, patch_code)

        en_notes = ET.parse(ROOT / "Defs" / "Misc" / "EW_UpdateNotes.xml").getroot()
        en_110 = en_notes.find("DMS.ElectronicWarfare.EWUpdateNoteDef[defName='DMS_EW_Update_1_1_0']")
        self.assertIsNotNone(en_110)
        en_desc = en_110.findtext("description") or ""
        self.assertIn("colonist unit", en_desc)
        self.assertNotIn("StackOverflow", en_desc)

        zh_notes = ET.parse(
            ROOT
            / "Languages"
            / "ChineseSimplified"
            / "DefInjected"
            / "DMS.ElectronicWarfare.EWUpdateNoteDef"
            / "EW_UpdateNotes.xml"
        ).getroot()
        zh_desc = zh_notes.findtext("DMS_EW_Update_1_1_0.description") or ""
        self.assertIn("殖民者单位", zh_desc)
        self.assertNotIn("死循环", zh_desc)

    def test_dmssr_cascade_dock_overseer_soft_compat_for_ghost(self):
        patch_path = (
            ROOT
            / "Source"
            / "DMS.ElectronicWarfare"
            / "Patches"
            / "Patch_DMSSRCascadeDockOverseer.cs"
        )
        self.assertTrue(patch_path.is_file(), patch_path)
        source = patch_path.read_text(encoding="utf-8")
        for token in (
            '"DMSSR.Hediffs.HediffComp_SchizophreniaEmitter"',
            '"GetHackOverseer"',
            "AccessTools.Method",
            "Type.EmptyTypes",
            '"DMS_Mech_Ghost"',
            "MechanitorUtility.IsMechanitor(pawn)",
            "pawn.relations == null",
            "pawn.mechanitor == null",
            "HediffComp __instance",
            "ref Pawn __result",
        ):
            self.assertIn(token, source)

        csproj = (ROOT / "Source" / "DMS.ElectronicWarfare" / "DMS.ElectronicWarfare.csproj").read_text(
            encoding="utf-8"
        ).lower()
        self.assertNotIn("dmssr", csproj)


if __name__ == "__main__":
    unittest.main()
