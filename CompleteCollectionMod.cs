using MelonLoader;
using PvZCompleteCollection2;
using PvZCompleteCollection2.Plants.Defs;
using PvZReCoreLib.Content;
using PvZReCoreLib.Util;
using UnityEngine;

[assembly: MelonInfo(typeof(CompleteCollectionMod), "Pvz Complete Collection2", "1.36", "Kedzie")]
[assembly: MelonGame("PopCap Games", "PvZ Replanted")]
[assembly: MelonAdditionalDependencies(new [] { "PvZReCoreLib" })]

namespace PvZCompleteCollection2;

public class CompleteCollectionMod : MelonMod
{
    #region Variables

    public static string ModId = "PvZCompleteCollection2";

    public static string EgyptianAssetBundleId = "PvZCC2_Backgrounds";
    public static string MintAssetBundleId = "PvZCC_MintAssets";
    public static string FirepeashooterBundleId = "PvZCC_FirepeashooterAssets";
    public static string BambooSpartanBundleId = "PvZCC_BambooSpartanAssets";
    public static string EndurianBundleId = "PvZCC_EndurianAssets";
    public static string CelerystalkerBundleId = "PvZCC_CelerystalkerAssets";
    public static string TumbleweedBundleId = "PvZCC_TumbleweedAssets";
    public static string IceweedBundleId = "PvZCC_IceweedAssets";
    public static string DuskLobberBundleId = "PvZCC_DuskLobberAssets";
    public static string PrimalWallnutBundleId = "PvZCC_PrimalWallnutAssets";
    public static string PeanutBundleId = "PvZCC_PeanutAssets";
    public static string PeapodBundleId = "PvZCC_PeapodAssets";
    public static string PrimalSunflowerBundleId = "PvZCC_PrimalSunflowerAssets";
    public static string GoldBloomBundleId = "PvZCC_GoldBloomAssets";
    public static string ChillyPepperBundleId = "PvZCC_ChillyPepperAssets";
    public static string BombegranateBundleId = "PvZCC_BombegranateAssets";
    public static string ExplodeONutBundleId = "PvZCC_ExplodeONutAssets";
    public static string StalliaBundleId = "PvZCC_StalliaAssets";
    public static string MegaGatlingBundleId = "PvZCC_MegaGatlingAssets";
    public static string PlantFoodBundleId = "PvZCC_PlantFoodAssets";
    public static string PrimalPotatoMineBundleId = "PvZCC_PrimalPotatoMineAssets";
    public static string PrimalPeashooterBundleId = "PvZCC_PrimalPeashooterAssets";
    public static string SnapdragonBundleId = "PvZCC_SnapdragonAssets";
    public static string AloeBundleId = "PvZCC_AloeAssets";
    public static string SpringBeanBundleId = "PvZCC_SpringBeanAssets";
    public static string ChardGuardBundleId = "PvZCC_ChardGuardAssets";
    public static string NightshadeBundleId = "PvZCC_NightshadeAssets";
    public static string SweetPotatoBundleId = "PvZCC_SweetPotatoAssets";
    public static string ColdSnapdragonBundleId = "PvZCC_ColdSnapdragonAssets";
    public static string StunionBundleId = "PvZCC_StunionAssets";
    public static string SourshotBundleId = "PvZCC_SourshotAssets";
    public static string PepperpultBundleId = "PvZCC_PepperpultAssets";
    public static string PVineBundleId = "PvZCC_PVineAssets";
    public static string ElectricPeashooterBundleId = "PvZCC_ElectricPeashooterAssets";
    public static string SnapPeaBundleId = "PvZCC_SnapPeaAssets";
    public static string InfinutBundleId = "PvZCC_InfinutAssets";
    public static string GuacodileBundleId = "PvZCC_GuacodileAssets";
    public static string HurrikaleBundleId = "PvZCC_HurrikaleAssets";
    public static string WasabiWhipBundleId = "PvZCC_WasabiWhipAssets";
    public static string GrimroseBundleId = "PvZCC_GrimroseAssets";
    public static string LaserBeanBundleId = "PvZCC_LaserBeanAssets";
    public static string UltomatoBundleId = "PvZCC_UltomatoAssets";
    public static string ThymeWarpBundleId = "PvZCC_ThymeWarpAssets";
    public static string ChiliBeanBundleId = "PvZCC_ChiliBeanAssets";
    public static string HomingThistleBundleId = "PvZCC_HomingThistleAssets";
    public static string SlingPeaBundleId = "PvZCC_SlingPeaAssets";
    public static string HammeruitBundleId = "PvZCC_HammeruitAssets";
    public static string SunBeanBundleId = "PvZCC_SunBeanAssets";
    public static string BlockoliBundleId = "PvZCC_BlockoliAssets";
    public static string AppleMortarBundleId = "PvZCC_AppleMortarAssets";
    public static string LavaGuavaBundleId = "PvZCC_LavaGuavaAssets";
    public static string DartichokeBundleId = "PvZCC_DartichokeAssets";
    public static string PuffballBundleId = "PvZCC_PuffballAssets";
    public static string BoomberryBundleId = "PvZCC_BoomberryAssets";
    public static string HotDateBundleId = "PvZCC_HotDateAssets";
    public static string KiwiBeastBundleId = "PvZCC_KiwiBeastAssets";
    public static string GhostPepperBundleId = "PvZCC_GhostPepperAssets";
    public static string HocusCrocusBundleId = "PvZCC_HocusCrocusAssets";
    public static string HeadbutterLettuceBundleId = "PvZCC_HeadbutterLettuceAssets";
    public static string ElectricBlueberryBundleId = "PvZCC_ElectricBlueberryAssets";
    public static string DevourBloomBundleId = "PvZCC_DevourBloomAssets";
    public static string BoingsettaBundleId = "PvZCC_BoingsettaAssets";
    public static string VamporciniBundleId = "PvZCC_VamporciniAssets";
    public static string SweetheartSnareBundleId = "PvZCC_SweetheartSnareAssets";
    public static string CitronBundleId = "PvZCC_CitronAssets";
    public static string DandelionBundleId = "PvZCC_DandelionAssets";
    public static string SakuraBundleId = "PvZCC_SakuraAssets";
    public static string MissileToeBundleId = "PvZCC_MissileToeAssets";
    public static string CoconutCannonBundleId = "PvZCC_CoconutCannonAssets";
    public static string BowlingBulbBundleId = "PvZCC_BowlingBulbAssets";
    public static string LightningReedBundleId = "PvZCC_LightningReedAssets";
    public static string ButtercupBundleId = "PvZCC_ButtercupAssets";
    public static string CornfettiPopperBundleId = "PvZCC_CornfettiPopperAssets";
    public static string EMPeachBundleId = "PvZCC_EMPeachAssets";
    public static string LemonaidBundleId = "PvZCC_LemonaidAssets";
    public static string PerfumeShroomBundleId = "PvZCC_PerfumeShroomAssets";
    public static string PhatBeetBundleId = "PvZCC_PhatBeetAssets";
    public static string ThornWhipBundleId = "PvZCC_ThornWhipAssets";
    public static string MagnifyingGrassBundleId = "PvZCC_MagnifyingGrassAssets";
    public static string PyroakBundleId = "PvZCC_PyroakAssets";
    public static string ZnakeLilyBundleId = "PvZCC_ZnakeLilyAssets";
    public static string ZoybeanPodBundleId = "PvZCC_ZoybeanPodAssets";
    public static string VoltSnapdragonBundleId = "PvZCC_VoltSnapdragonAssets";
    public static string BananaBundleId = "PvZCC_BananaAssets";
    public static string AkeeBundleId = "PvZCC_AkeeAssets";
    public static string GrapeshotBundleId = "PvZCC_GrapeshotAssets";
    public static string JackOLanternBundleId = "PvZCC_JackOLanternAssets";
    public static string ToadstoolBundleId = "PvZCC_ToadstoolAssets";
    public static string CaulipowerBundleId = "PvZCC_CaulipowerAssets";
    public static string RotobagaBundleId = "PvZCC_RotobagaAssets";
    public static string RedStingerBundleId = "PvZCC_RedStingerAssets";
    public static string GooPeashooterBundleId = "PvZCC_GooPeashooterAssets";
    public static string ImpPearBundleId = "PvZCC_ImpPearAssets";
    public static string ParsnipBundleId = "PvZCC_ParsnipAssets";
    public static string StrawburstBundleId = "PvZCC_StrawburstAssets";
    public static string ElectricCurrantBundleId = "PvZCC_ElectricCurrantAssets";
    public static string SolarTomatoBundleId = "PvZCC_SolarTomatoAssets";
    public static string ShrinkingVioletBundleId = "PvZCC_ShrinkingVioletAssets";
    public static string TurkeypultBundleId = "PvZCC_TurkeypultAssets";
    public static string HeathSeekerBundleId = "PvZCC_HeathSeekerAssets";
    public static string MeteorFlowerBundleId = "PvZCC_MeteorFlowerAssets";
    public static string ElectricPeelBundleId = "PvZCC_ElectricPeelAssets";

    #endregion

    #region Constructors



    #endregion

    #region Methods

    public override void OnLateInitializeMelon()
    {
        base.OnLateInitializeMelon();

        RegistryBridge.OnRegistryBridgeInit += () =>
        {
            // The almanac background the plants use, in a bundle and under a key of our own, so the
            // original CompleteCollection mod does not have to be installed. When it is, the two do
            // not collide: it keeps "PvZCC_EgyptianAssets" (RegisterAssetBundle is a plain
            // Dictionary.Add, and Unity refuses to load the same bundle file twice).
            RegistryBridge.RegisterAssetBundle(EgyptianAssetBundleId, "Mods/CompleteCollection/pvzcc2backgroundbundle");
            // The Mint bundle is not registered: only the original mod's EnlightenMint uses it.

            RegistryBridge.RegisterAssetBundle(FirepeashooterBundleId, "Mods/CompleteCollection/pvzfirepeashooterbundle");
            RegistryBridge.RegisterAssetBundle(BambooSpartanBundleId, "Mods/CompleteCollection/pvzbamboospartanbundle");
            RegistryBridge.RegisterAssetBundle(EndurianBundleId, "Mods/CompleteCollection/pvzendurianbundle");
            RegistryBridge.RegisterAssetBundle(CelerystalkerBundleId, "Mods/CompleteCollection/pvzcelerystalkerbundle");
            RegistryBridge.RegisterAssetBundle(TumbleweedBundleId, "Mods/CompleteCollection/pvztumbleweedbundle");
            RegistryBridge.RegisterAssetBundle(IceweedBundleId, "Mods/CompleteCollection/pvziceweedbundle");
            RegistryBridge.RegisterAssetBundle(DuskLobberBundleId, "Mods/CompleteCollection/pvzdusklobberbundle");
            RegistryBridge.RegisterAssetBundle(PrimalWallnutBundleId, "Mods/CompleteCollection/pvzprimal_wallnutbundle");
            RegistryBridge.RegisterAssetBundle(PeanutBundleId, "Mods/CompleteCollection/pvzpeanutbundle");
            RegistryBridge.RegisterAssetBundle(PeapodBundleId, "Mods/CompleteCollection/pvzpeapodbundle");
            RegistryBridge.RegisterAssetBundle(PrimalSunflowerBundleId, "Mods/CompleteCollection/pvzprimal_sunflowerbundle");
            RegistryBridge.RegisterAssetBundle(GoldBloomBundleId, "Mods/CompleteCollection/pvzgoldbloombundle");
            RegistryBridge.RegisterAssetBundle(ChillyPepperBundleId, "Mods/CompleteCollection/pvzchillypepperbundle");
            RegistryBridge.RegisterAssetBundle(BombegranateBundleId, "Mods/CompleteCollection/pvzbombegranatebundle");
            RegistryBridge.RegisterAssetBundle(ExplodeONutBundleId, "Mods/CompleteCollection/pvzexplodeonutbundle");
            RegistryBridge.RegisterAssetBundle(StalliaBundleId, "Mods/CompleteCollection/pvzstalliabundle");
            RegistryBridge.RegisterAssetBundle(MegaGatlingBundleId, "Mods/CompleteCollection/pvzmegagatlingbundle");
            Plants.PlantFoods.PlantFoodSet.Register();
            RegistryBridge.RegisterAssetBundle(PrimalPotatoMineBundleId, "Mods/CompleteCollection/pvzprimal_potatominebundle");
            RegistryBridge.RegisterAssetBundle(PrimalPeashooterBundleId, "Mods/CompleteCollection/pvzprimal_peashooterbundle");
            RegistryBridge.RegisterAssetBundle(SnapdragonBundleId, "Mods/CompleteCollection/pvzsnapdragonbundle");
            RegistryBridge.RegisterAssetBundle(AloeBundleId, "Mods/CompleteCollection/pvzaloebundle");
            RegistryBridge.RegisterAssetBundle(SpringBeanBundleId, "Mods/CompleteCollection/pvzspringbeanbundle");
            RegistryBridge.RegisterAssetBundle(ChardGuardBundleId, "Mods/CompleteCollection/pvzchardguardbundle");
            RegistryBridge.RegisterAssetBundle(NightshadeBundleId, "Mods/CompleteCollection/pvznightshadebundle");
            RegistryBridge.RegisterAssetBundle(SweetPotatoBundleId, "Mods/CompleteCollection/pvzsweetpotatobundle");
            RegistryBridge.RegisterAssetBundle(ColdSnapdragonBundleId, "Mods/CompleteCollection/pvzcold_snapdragonbundle");
            RegistryBridge.RegisterAssetBundle(StunionBundleId, "Mods/CompleteCollection/pvzstunionbundle");
            RegistryBridge.RegisterAssetBundle(SourshotBundleId, "Mods/CompleteCollection/pvzsourshotbundle");
            RegistryBridge.RegisterAssetBundle(PepperpultBundleId, "Mods/CompleteCollection/pvzpepperpultbundle");
            RegistryBridge.RegisterAssetBundle(PVineBundleId, "Mods/CompleteCollection/pvzpvinebundle");
            RegistryBridge.RegisterAssetBundle(ElectricPeashooterBundleId, "Mods/CompleteCollection/pvzelectric_peashooterbundle");
            RegistryBridge.RegisterAssetBundle(SnapPeaBundleId, "Mods/CompleteCollection/pvzsnappeabundle");
            RegistryBridge.RegisterAssetBundle(InfinutBundleId, "Mods/CompleteCollection/pvzinfinutbundle");
            RegistryBridge.RegisterAssetBundle(GuacodileBundleId, "Mods/CompleteCollection/pvzguacodilebundle");
            RegistryBridge.RegisterAssetBundle(HurrikaleBundleId, "Mods/CompleteCollection/pvzhurrikalebundle");
            RegistryBridge.RegisterAssetBundle(WasabiWhipBundleId, "Mods/CompleteCollection/pvzwasabiwhipbundle");
            RegistryBridge.RegisterAssetBundle(GrimroseBundleId, "Mods/CompleteCollection/pvzgrimrosebundle");
            RegistryBridge.RegisterAssetBundle(LaserBeanBundleId, "Mods/CompleteCollection/pvzlaserbeanbundle");
            RegistryBridge.RegisterAssetBundle(UltomatoBundleId, "Mods/CompleteCollection/pvzultomatobundle");
            RegistryBridge.RegisterAssetBundle(ThymeWarpBundleId, "Mods/CompleteCollection/pvzthymewarpbundle");
            RegistryBridge.RegisterAssetBundle(ChiliBeanBundleId, "Mods/CompleteCollection/pvzchilibeanbundle");
            RegistryBridge.RegisterAssetBundle(HomingThistleBundleId, "Mods/CompleteCollection/pvzhomingthistlebundle");
            RegistryBridge.RegisterAssetBundle(SlingPeaBundleId, "Mods/CompleteCollection/pvzslingpeabundle");
            RegistryBridge.RegisterAssetBundle(HammeruitBundleId, "Mods/CompleteCollection/pvzhammeruitbundle");
            RegistryBridge.RegisterAssetBundle(SunBeanBundleId, "Mods/CompleteCollection/pvzsunbeanbundle");
            RegistryBridge.RegisterAssetBundle(BlockoliBundleId, "Mods/CompleteCollection/pvzblockolibundle");
            RegistryBridge.RegisterAssetBundle(AppleMortarBundleId, "Mods/CompleteCollection/pvzapplemortarbundle");
            RegistryBridge.RegisterAssetBundle(LavaGuavaBundleId, "Mods/CompleteCollection/pvzlavaguavabundle");
            RegistryBridge.RegisterAssetBundle(DartichokeBundleId, "Mods/CompleteCollection/pvzdartichokebundle");
            RegistryBridge.RegisterAssetBundle(PuffballBundleId, "Mods/CompleteCollection/pvzpuffballbundle");
            RegistryBridge.RegisterAssetBundle(BoomberryBundleId, "Mods/CompleteCollection/pvzboomberrybundle");
            RegistryBridge.RegisterAssetBundle(HotDateBundleId, "Mods/CompleteCollection/pvzhotdatebundle");
            RegistryBridge.RegisterAssetBundle(KiwiBeastBundleId, "Mods/CompleteCollection/pvzkiwibeastbundle");
            RegistryBridge.RegisterAssetBundle(GhostPepperBundleId, "Mods/CompleteCollection/pvzghostpepperbundle");
            RegistryBridge.RegisterAssetBundle(HocusCrocusBundleId, "Mods/CompleteCollection/pvzhocus_crocusbundle");
            RegistryBridge.RegisterAssetBundle(HeadbutterLettuceBundleId, "Mods/CompleteCollection/pvzheadbutter_lettucebundle");
            RegistryBridge.RegisterAssetBundle(ElectricBlueberryBundleId, "Mods/CompleteCollection/pvzelectricblueberrybundle");
            RegistryBridge.RegisterAssetBundle(DevourBloomBundleId, "Mods/CompleteCollection/pvzdevourbloombundle");
            RegistryBridge.RegisterAssetBundle(BoingsettaBundleId, "Mods/CompleteCollection/pvzboingsettabundle");
            RegistryBridge.RegisterAssetBundle(VamporciniBundleId, "Mods/CompleteCollection/pvzvamporcinibundle");
            RegistryBridge.RegisterAssetBundle(SweetheartSnareBundleId, "Mods/CompleteCollection/pvzsweetheartsnarebundle");
            RegistryBridge.RegisterAssetBundle(CitronBundleId, "Mods/CompleteCollection/pvzcitronbundle");
            RegistryBridge.RegisterAssetBundle(DandelionBundleId, "Mods/CompleteCollection/pvzdandelionbundle");
            RegistryBridge.RegisterAssetBundle(SakuraBundleId, "Mods/CompleteCollection/pvzsakurabundle");
            RegistryBridge.RegisterAssetBundle(MissileToeBundleId, "Mods/CompleteCollection/pvzmissile_toebundle");
            RegistryBridge.RegisterAssetBundle(CoconutCannonBundleId, "Mods/CompleteCollection/pvzcoconutcannonbundle");
            RegistryBridge.RegisterAssetBundle(BowlingBulbBundleId, "Mods/CompleteCollection/pvzbowlingbulbbundle");
            RegistryBridge.RegisterAssetBundle(LightningReedBundleId, "Mods/CompleteCollection/pvzlightningreedbundle");
            RegistryBridge.RegisterAssetBundle(ButtercupBundleId, "Mods/CompleteCollection/pvzbuttercupbundle");
            RegistryBridge.RegisterAssetBundle(CornfettiPopperBundleId, "Mods/CompleteCollection/pvzcornfettipopperbundle");
            RegistryBridge.RegisterAssetBundle(EMPeachBundleId, "Mods/CompleteCollection/pvzempeachbundle");
            RegistryBridge.RegisterAssetBundle(LemonaidBundleId, "Mods/CompleteCollection/pvzlemonaidbundle");
            RegistryBridge.RegisterAssetBundle(PerfumeShroomBundleId, "Mods/CompleteCollection/pvzperfshroombundle");
            RegistryBridge.RegisterAssetBundle(PhatBeetBundleId, "Mods/CompleteCollection/pvzphatbeetsbundle");
            RegistryBridge.RegisterAssetBundle(ThornWhipBundleId, "Mods/CompleteCollection/pvzthornwhipbundle");
            RegistryBridge.RegisterAssetBundle(MagnifyingGrassBundleId, "Mods/CompleteCollection/pvzmagnifying_grassbundle");
            RegistryBridge.RegisterAssetBundle(PyroakBundleId, "Mods/CompleteCollection/pvzpyroakbundle");
            RegistryBridge.RegisterAssetBundle(ZnakeLilyBundleId, "Mods/CompleteCollection/pvzznakelilybundle");
            RegistryBridge.RegisterAssetBundle(ZoybeanPodBundleId, "Mods/CompleteCollection/pvzzoybeanpodbundle");
            RegistryBridge.RegisterAssetBundle(VoltSnapdragonBundleId, "Mods/CompleteCollection/pvzvoltsnapdragonbundle");
            RegistryBridge.RegisterAssetBundle(BananaBundleId, "Mods/CompleteCollection/pvzbananabundle");
            RegistryBridge.RegisterAssetBundle(AkeeBundleId, "Mods/CompleteCollection/pvzakeebundle");
            RegistryBridge.RegisterAssetBundle(GrapeshotBundleId, "Mods/CompleteCollection/pvzgrapeshotbundle");
            RegistryBridge.RegisterAssetBundle(JackOLanternBundleId, "Mods/CompleteCollection/pvzjackolanternbundle");
            RegistryBridge.RegisterAssetBundle(ToadstoolBundleId, "Mods/CompleteCollection/pvztoadstoolbundle");
            RegistryBridge.RegisterAssetBundle(CaulipowerBundleId, "Mods/CompleteCollection/pvzcaulipowerbundle");
            RegistryBridge.RegisterAssetBundle(RotobagaBundleId, "Mods/CompleteCollection/pvzrotorutabagabundle");
            RegistryBridge.RegisterAssetBundle(RedStingerBundleId, "Mods/CompleteCollection/pvzredstingerbundle");
            RegistryBridge.RegisterAssetBundle(GooPeashooterBundleId, "Mods/CompleteCollection/pvzgoopeashooterbundle");
            RegistryBridge.RegisterAssetBundle(ImpPearBundleId, "Mods/CompleteCollection/pvzimpearbundle");
            RegistryBridge.RegisterAssetBundle(ParsnipBundleId, "Mods/CompleteCollection/pvzparsnipbundle");
            RegistryBridge.RegisterAssetBundle(StrawburstBundleId, "Mods/CompleteCollection/pvzstrawburstbundle");
            RegistryBridge.RegisterAssetBundle(ElectricCurrantBundleId, "Mods/CompleteCollection/pvzelectriccurrantbundle");
            RegistryBridge.RegisterAssetBundle(SolarTomatoBundleId, "Mods/CompleteCollection/pvzsolar_tomatobundle");
            RegistryBridge.RegisterAssetBundle(ShrinkingVioletBundleId, "Mods/CompleteCollection/pvzshrinking_violetbundle");
            RegistryBridge.RegisterAssetBundle(TurkeypultBundleId, "Mods/CompleteCollection/pvzturkeypultbundle");
            RegistryBridge.RegisterAssetBundle(HeathSeekerBundleId, "Mods/CompleteCollection/pvzheathseekerbundle");
            RegistryBridge.RegisterAssetBundle(MeteorFlowerBundleId, "Mods/CompleteCollection/pvzmeteorflowerbundle");
            RegistryBridge.RegisterAssetBundle(ElectricPeelBundleId, "Mods/CompleteCollection/pvzelectricpeelbundle");

        };

        CustomContentRegistry.PostInit += () =>
        {
            // Standalone build: only our own FirePeashooter is registered here so this
            // can run alongside the original CompleteCollection mod without duplicate
            // seed packets. These 4 stay compiled into the DLL but inactive.
            // CustomContentRegistry.RegisterCustomProjectile(ScriptableObject.CreateInstance<BloomerangProjectileDefinition>());
            // CustomContentRegistry.RegisterCustomPlant(ScriptableObject.CreateInstance<BloomerangDefinition>());
            //
            // CustomContentRegistry.RegisterCustomPlant(ScriptableObject.CreateInstance<BonkchoyDefinition>());
            //
            // CustomContentRegistry.RegisterCustomPlant(ScriptableObject.CreateInstance<IcebergLettuceDefinition>());
            //
            // CustomContentRegistry.RegisterCustomPlant(ScriptableObject.CreateInstance<EnlightenMintDefinition>());

            CustomContentRegistry.RegisterCustomPlant(ScriptableObject.CreateInstance<FirePeashooterDefinition>());
            CustomContentRegistry.RegisterCustomPlant(ScriptableObject.CreateInstance<BambooSpartanDefinition>());
            CustomContentRegistry.RegisterCustomPlant(ScriptableObject.CreateInstance<EndurianDefinition>());
            CustomContentRegistry.RegisterCustomPlant(ScriptableObject.CreateInstance<CelerystalkerDefinition>());

            CustomContentRegistry.RegisterCustomProjectile(ScriptableObject.CreateInstance<TumbleweedProjectileDefinition>());
            CustomContentRegistry.RegisterCustomPlant(ScriptableObject.CreateInstance<TumbleweedDefinition>());

            CustomContentRegistry.RegisterCustomPlant(ScriptableObject.CreateInstance<IceweedDefinition>());

            CustomContentRegistry.RegisterCustomProjectile(ScriptableObject.CreateInstance<DuskLobberProjectileDefinition>());
            CustomContentRegistry.RegisterCustomPlant(ScriptableObject.CreateInstance<DuskLobberDefinition>());

            CustomContentRegistry.RegisterCustomPlant(ScriptableObject.CreateInstance<PrimalWallnutDefinition>());
            CustomContentRegistry.RegisterCustomPlant(ScriptableObject.CreateInstance<PeanutDefinition>());
            CustomContentRegistry.RegisterCustomPlant(ScriptableObject.CreateInstance<PeapodDefinition>());
            CustomContentRegistry.RegisterCustomPlant(ScriptableObject.CreateInstance<PrimalSunflowerDefinition>());
            CustomContentRegistry.RegisterCustomPlant(ScriptableObject.CreateInstance<GoldBloomDefinition>());
            CustomContentRegistry.RegisterCustomPlant(ScriptableObject.CreateInstance<ChillyPepperDefinition>());
            CustomContentRegistry.RegisterCustomPlant(ScriptableObject.CreateInstance<BombegranateDefinition>());
            CustomContentRegistry.RegisterCustomPlant(ScriptableObject.CreateInstance<ExplodeONutDefinition>());
            CustomContentRegistry.RegisterCustomPlant(ScriptableObject.CreateInstance<StalliaDefinition>());
            CustomContentRegistry.RegisterCustomProjectile(ScriptableObject.CreateInstance<MegaGatlingGiantPeaDefinition>());
            CustomContentRegistry.RegisterCustomPlant(ScriptableObject.CreateInstance<MegaGatlingDefinition>());

            CustomContentRegistry.RegisterCustomPlant(ScriptableObject.CreateInstance<PrimalPotatoMineDefinition>());
            CustomContentRegistry.RegisterCustomProjectile(ScriptableObject.CreateInstance<PrimalPeaProjectileDefinition>());
            CustomContentRegistry.RegisterCustomPlant(ScriptableObject.CreateInstance<PrimalPeashooterDefinition>());
            CustomContentRegistry.RegisterCustomPlant(ScriptableObject.CreateInstance<SnapdragonDefinition>());
            CustomContentRegistry.RegisterCustomPlant(ScriptableObject.CreateInstance<AloeDefinition>());
            CustomContentRegistry.RegisterCustomPlant(ScriptableObject.CreateInstance<SpringBeanDefinition>());
            CustomContentRegistry.RegisterCustomPlant(ScriptableObject.CreateInstance<ChardGuardDefinition>());
            CustomContentRegistry.RegisterCustomPlant(ScriptableObject.CreateInstance<NightshadeDefinition>());
            CustomContentRegistry.RegisterCustomPlant(ScriptableObject.CreateInstance<SweetPotatoDefinition>());
            CustomContentRegistry.RegisterCustomPlant(ScriptableObject.CreateInstance<ColdSnapdragonDefinition>());
            CustomContentRegistry.RegisterCustomPlant(ScriptableObject.CreateInstance<StunionDefinition>());
            CustomContentRegistry.RegisterCustomProjectile(ScriptableObject.CreateInstance<SourshotProjectileDefinition>());
            CustomContentRegistry.RegisterCustomPlant(ScriptableObject.CreateInstance<SourshotDefinition>());
            CustomContentRegistry.RegisterCustomProjectile(ScriptableObject.CreateInstance<PepperpultProjectileDefinition>());
            CustomContentRegistry.RegisterCustomPlant(ScriptableObject.CreateInstance<PepperpultDefinition>());
            CustomContentRegistry.RegisterCustomProjectile(ScriptableObject.CreateInstance<PVineProjectileDefinition>());
            CustomContentRegistry.RegisterCustomPlant(ScriptableObject.CreateInstance<PVineDefinition>());
            CustomContentRegistry.RegisterCustomProjectile(ScriptableObject.CreateInstance<ElectricPeaProjectileDefinition>());
            CustomContentRegistry.RegisterCustomPlant(ScriptableObject.CreateInstance<ElectricPeashooterDefinition>());
            CustomContentRegistry.RegisterCustomProjectile(ScriptableObject.CreateInstance<SnapPeaHeadProjectileDefinition>());
            CustomContentRegistry.RegisterCustomProjectile(ScriptableObject.CreateInstance<SnapPeaPeaProjectileDefinition>());
            CustomContentRegistry.RegisterCustomPlant(ScriptableObject.CreateInstance<SnapPeaDefinition>());
            CustomContentRegistry.RegisterCustomPlant(ScriptableObject.CreateInstance<InfinutDefinition>());
            CustomContentRegistry.RegisterCustomProjectile(ScriptableObject.CreateInstance<GuacodileProjectileDefinition>());
            CustomContentRegistry.RegisterCustomProjectile(ScriptableObject.CreateInstance<GuacodileChompProjectileDefinition>());
            CustomContentRegistry.RegisterCustomPlant(ScriptableObject.CreateInstance<GuacodileDefinition>());
            CustomContentRegistry.RegisterCustomPlant(ScriptableObject.CreateInstance<HurrikaleDefinition>());
            CustomContentRegistry.RegisterCustomPlant(ScriptableObject.CreateInstance<WasabiWhipDefinition>());
            CustomContentRegistry.RegisterCustomPlant(ScriptableObject.CreateInstance<GrimroseDefinition>());
            CustomContentRegistry.RegisterCustomPlant(ScriptableObject.CreateInstance<LaserBeanDefinition>());
            CustomContentRegistry.RegisterCustomPlant(ScriptableObject.CreateInstance<UltomatoDefinition>());
            CustomContentRegistry.RegisterCustomPlant(ScriptableObject.CreateInstance<ThymeWarpDefinition>());
            CustomContentRegistry.RegisterCustomPlant(ScriptableObject.CreateInstance<ChiliBeanDefinition>());
            CustomContentRegistry.RegisterCustomProjectile(ScriptableObject.CreateInstance<HomingThistleProjectileDefinition>());
            CustomContentRegistry.RegisterCustomPlant(ScriptableObject.CreateInstance<HomingThistleDefinition>());
            CustomContentRegistry.RegisterCustomProjectile(ScriptableObject.CreateInstance<SlingPeaProjectileDefinition>());
            CustomContentRegistry.RegisterCustomPlant(ScriptableObject.CreateInstance<SlingPeaDefinition>());
            CustomContentRegistry.RegisterCustomPlant(ScriptableObject.CreateInstance<HammeruitDefinition>());
            CustomContentRegistry.RegisterCustomPlant(ScriptableObject.CreateInstance<SunBeanDefinition>());
            CustomContentRegistry.RegisterCustomPlant(ScriptableObject.CreateInstance<BlockoliDefinition>());
            CustomContentRegistry.RegisterCustomProjectile(ScriptableObject.CreateInstance<AppleMortarProjectileDefinition>());
            CustomContentRegistry.RegisterCustomPlant(ScriptableObject.CreateInstance<AppleMortarDefinition>());
            CustomContentRegistry.RegisterCustomPlant(ScriptableObject.CreateInstance<LavaGuavaDefinition>());
            CustomContentRegistry.RegisterCustomProjectile(ScriptableObject.CreateInstance<DartichokeLeafProjectileDefinition>());
            CustomContentRegistry.RegisterCustomProjectile(ScriptableObject.CreateInstance<DartichokeCritProjectileDefinition>());
            CustomContentRegistry.RegisterCustomPlant(ScriptableObject.CreateInstance<DartichokeDefinition>());
            CustomContentRegistry.RegisterCustomPlant(ScriptableObject.CreateInstance<PuffballDefinition>());
            CustomContentRegistry.RegisterCustomProjectile(ScriptableObject.CreateInstance<BoomberryProjectileDefinition>());
            CustomContentRegistry.RegisterCustomPlant(ScriptableObject.CreateInstance<BoomberryDefinition>());
            CustomContentRegistry.RegisterCustomPlant(ScriptableObject.CreateInstance<HotDateDefinition>());
            CustomContentRegistry.RegisterCustomPlant(ScriptableObject.CreateInstance<KiwiBeastDefinition>());
            CustomContentRegistry.RegisterCustomPlant(ScriptableObject.CreateInstance<GhostPepperDefinition>());
            CustomContentRegistry.RegisterCustomPlant(ScriptableObject.CreateInstance<HocusCrocusDefinition>());
            CustomContentRegistry.RegisterCustomPlant(ScriptableObject.CreateInstance<HeadbutterLettuceDefinition>());
            CustomContentRegistry.RegisterCustomPlant(ScriptableObject.CreateInstance<ElectricBlueberryDefinition>());
            CustomContentRegistry.RegisterCustomPlant(ScriptableObject.CreateInstance<DevourBloomDefinition>());
            CustomContentRegistry.RegisterCustomPlant(ScriptableObject.CreateInstance<BoingsettaDefinition>());
            CustomContentRegistry.RegisterCustomPlant(ScriptableObject.CreateInstance<VamporciniDefinition>());
            CustomContentRegistry.RegisterCustomPlant(ScriptableObject.CreateInstance<SweetheartSnareDefinition>());
            CustomContentRegistry.RegisterCustomProjectile(ScriptableObject.CreateInstance<CitronProjectileDefinition>());
            CustomContentRegistry.RegisterCustomPlant(ScriptableObject.CreateInstance<CitronDefinition>());
            CustomContentRegistry.RegisterCustomProjectile(ScriptableObject.CreateInstance<DandelionProjectileDefinition>());
            CustomContentRegistry.RegisterCustomPlant(ScriptableObject.CreateInstance<DandelionDefinition>());
            CustomContentRegistry.RegisterCustomPlant(ScriptableObject.CreateInstance<SakuraDefinition>());
            CustomContentRegistry.RegisterCustomProjectile(ScriptableObject.CreateInstance<MissileToeProjectileDefinition>());
            CustomContentRegistry.RegisterCustomPlant(ScriptableObject.CreateInstance<MissileToeDefinition>());
            CustomContentRegistry.RegisterCustomProjectile(ScriptableObject.CreateInstance<CoconutCannonProjectileDefinition>());
            CustomContentRegistry.RegisterCustomPlant(ScriptableObject.CreateInstance<CoconutCannonDefinition>());
            CustomContentRegistry.RegisterCustomProjectile(ScriptableObject.CreateInstance<BowlingBulbSmallProjectileDefinition>());
            CustomContentRegistry.RegisterCustomProjectile(ScriptableObject.CreateInstance<BowlingBulbMediumProjectileDefinition>());
            CustomContentRegistry.RegisterCustomProjectile(ScriptableObject.CreateInstance<BowlingBulbLargeProjectileDefinition>());
            CustomContentRegistry.RegisterCustomPlant(ScriptableObject.CreateInstance<BowlingBulbDefinition>());
            CustomContentRegistry.RegisterCustomPlant(ScriptableObject.CreateInstance<LightningReedDefinition>());
            CustomContentRegistry.RegisterCustomPlant(ScriptableObject.CreateInstance<ButtercupDefinition>());
            CustomContentRegistry.RegisterCustomProjectile(ScriptableObject.CreateInstance<CornfettiProjectileDefinition>());
            CustomContentRegistry.RegisterCustomPlant(ScriptableObject.CreateInstance<CornfettiPopperDefinition>());
            CustomContentRegistry.RegisterCustomPlant(ScriptableObject.CreateInstance<EMPeachDefinition>());
            CustomContentRegistry.RegisterCustomPlant(ScriptableObject.CreateInstance<LemonaidDefinition>());
            CustomContentRegistry.RegisterCustomPlant(ScriptableObject.CreateInstance<PerfumeShroomDefinition>());
            CustomContentRegistry.RegisterCustomPlant(ScriptableObject.CreateInstance<PhatBeetDefinition>());
            CustomContentRegistry.RegisterCustomPlant(ScriptableObject.CreateInstance<ThornWhipDefinition>());
            CustomContentRegistry.RegisterCustomPlant(ScriptableObject.CreateInstance<MagnifyingGrassDefinition>());
            CustomContentRegistry.RegisterCustomPlant(ScriptableObject.CreateInstance<ScorchoakDefinition>());
            CustomContentRegistry.RegisterCustomPlant(ScriptableObject.CreateInstance<ZnakeLilyDefinition>());
            CustomContentRegistry.RegisterCustomPlant(ScriptableObject.CreateInstance<ZoybeanPodDefinition>());
            CustomContentRegistry.RegisterCustomPlant(ScriptableObject.CreateInstance<VoltSnapdragonDefinition>());
            CustomContentRegistry.RegisterCustomProjectile(ScriptableObject.CreateInstance<BananaProjectileDefinition>());
            CustomContentRegistry.RegisterCustomPlant(ScriptableObject.CreateInstance<BananaLauncherDefinition>());
            CustomContentRegistry.RegisterCustomProjectile(ScriptableObject.CreateInstance<AkeeProjectileDefinition>());
            CustomContentRegistry.RegisterCustomPlant(ScriptableObject.CreateInstance<AkeeDefinition>());
            CustomContentRegistry.RegisterCustomProjectile(ScriptableObject.CreateInstance<GrapeProjectileDefinition>());
            CustomContentRegistry.RegisterCustomPlant(ScriptableObject.CreateInstance<GrapeshotDefinition>());
            CustomContentRegistry.RegisterCustomPlant(ScriptableObject.CreateInstance<JackOLanternDefinition>());
            CustomContentRegistry.RegisterCustomPlant(ScriptableObject.CreateInstance<ToadstoolDefinition>());
            CustomContentRegistry.RegisterCustomPlant(ScriptableObject.CreateInstance<CaulipowerDefinition>());
            CustomContentRegistry.RegisterCustomPlant(ScriptableObject.CreateInstance<RotobagaDefinition>());
            RedStingerPetalDefinition.Weak = false;
            CustomContentRegistry.RegisterCustomProjectile(ScriptableObject.CreateInstance<RedStingerPetalDefinition>());
            RedStingerPetalDefinition.Weak = true;
            CustomContentRegistry.RegisterCustomProjectile(ScriptableObject.CreateInstance<RedStingerPetalDefinition>());
            CustomContentRegistry.RegisterCustomPlant(ScriptableObject.CreateInstance<RedStingerDefinition>());
            CustomContentRegistry.RegisterCustomProjectile(ScriptableObject.CreateInstance<GooPeaDefinition>());
            CustomContentRegistry.RegisterCustomPlant(ScriptableObject.CreateInstance<GooPeashooterDefinition>());
            CustomContentRegistry.RegisterCustomPlant(ScriptableObject.CreateInstance<ImpPearDefinition>());
            CustomContentRegistry.RegisterCustomPlant(ScriptableObject.CreateInstance<ParsnipDefinition>());
            CustomContentRegistry.RegisterCustomPlant(ScriptableObject.CreateInstance<StrawburstDefinition>());
            CustomContentRegistry.RegisterCustomPlant(ScriptableObject.CreateInstance<ElectricCurrantDefinition>());
            CustomContentRegistry.RegisterCustomPlant(ScriptableObject.CreateInstance<SolarTomatoDefinition>());
            CustomContentRegistry.RegisterCustomPlant(ScriptableObject.CreateInstance<ShrinkingVioletDefinition>());
            CustomContentRegistry.RegisterCustomPlant(ScriptableObject.CreateInstance<TurkeypultDefinition>());
            CustomContentRegistry.RegisterCustomPlant(ScriptableObject.CreateInstance<HeathSeekerDefinition>());
            CustomContentRegistry.RegisterCustomPlant(ScriptableObject.CreateInstance<MeteorFlowerDefinition>());
            CustomContentRegistry.RegisterCustomPlant(ScriptableObject.CreateInstance<ElectricPeelDefinition>());

            ZombieCards.RegisterAll();

            // Plants only other plants make. Last, so that they never shift another plant's SeedType (saved games).
            CustomContentRegistry.RegisterCustomPlant(ScriptableObject.CreateInstance<InfinutShieldDefinition>());

            // Added later than the shields above: after them, for the same reason.
            ZombieCards.RegisterZomboss();
        };
    }

    #endregion
}
