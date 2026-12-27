using System.Collections.Generic;

enum Aspect { quadruped, bird, fish, serpent, arachnid, insect, cetacean, cephalopod, jelly }
enum HeadShape { round, wedge, flat, @long, blunt }
enum EarShape { pointy, round, @long, floppy, tiny, tufted, bigEars, none }
enum MuzzleShape { soft, @long, blunt, disc, beak, none }
enum LegStyle { plantigrade, digitigrade, hoofed, tiny }
enum Gait { walk, scamper, waddle, slither, scuttle, flutter, pulse, swim, hop }
enum Extra { trunk, hump, mane, ruff, antlers, bigEars, shell, whiskers, tusks, crest, lure, webbed, pouches, forkedTail, pointedWings }
enum AnimalGroup { cats, heroes, pandas, dinos, ocean, birds, farm, wild, reptile, small, invert, friends, custom }

sealed class SpeciesProfile
{
    public Aspect aspect;
    public HeadShape head;
    public EarShape ears;
    public MuzzleShape muzzle;
    public LegStyle legs;
    public Gait gait;
    public Extra[] extras;
    public float neck, legLen, bodyLen, girth, headSize, tailLen;
    public TailKind tail;
    public Pattern pattern;
    public AnimalGroup group;
}

static class Catalogue
{
    public static string[] GroupLabels => Style.Labels<AnimalGroup>("group");

    public static AnimalGroup Group(this Animal a) => a switch
    {
        Animal.panda or Animal.redpanda => AnimalGroup.pandas,
        Animal.trex or Animal.triceratops or Animal.stegosaurus or Animal.pinkdino => AnimalGroup.dinos,
        Animal.fish or Animal.shark or Animal.seal or Animal.dolphin or Animal.turtle or Animal.penguin => AnimalGroup.ocean,
        Animal.rooster or Animal.goose or Animal.owl => AnimalGroup.birds,
        Animal.crab or Animal.frog or Animal.squirrel or Animal.pig or Animal.hedgehog or Animal.giraffe => AnimalGroup.friends,
        _ => a.Profile()?.group ?? AnimalGroup.cats
    };

    public static SpeciesProfile Profile(this Animal a) => profiles.TryGetValue(a, out var p) ? p : null;

    static readonly Dictionary<Animal, SpeciesProfile> profiles = new Dictionary<Animal, SpeciesProfile> {
        [Animal.cow] = new SpeciesProfile {
            aspect = Aspect.quadruped, head = HeadShape.@long, ears = EarShape.floppy, muzzle = MuzzleShape.blunt,
            legs = LegStyle.hoofed, gait = Gait.walk, extras = new Extra[] { Extra.mane },
            neck = 1.35f, legLen = 1.35f, bodyLen = 1.2f, girth = 1.15f, headSize = 1.05f,
            tail = TailKind.classic, tailLen = 1.1f, pattern = Pattern.patches, group = AnimalGroup.farm
        },
        [Animal.sheep] = new SpeciesProfile {
            aspect = Aspect.quadruped, head = HeadShape.round, ears = EarShape.floppy, muzzle = MuzzleShape.blunt,
            legs = LegStyle.hoofed, gait = Gait.walk, extras = new Extra[] { Extra.ruff },
            neck = 1.0f, legLen = 0.85f, bodyLen = 1.05f, girth = 1.25f, headSize = 0.9f,
            tail = TailKind.puff, tailLen = 0.4f, pattern = Pattern.solid, group = AnimalGroup.farm
        },
        [Animal.horse] = new SpeciesProfile {
            aspect = Aspect.quadruped, head = HeadShape.@long, ears = EarShape.pointy, muzzle = MuzzleShape.@long,
            legs = LegStyle.hoofed, gait = Gait.walk, extras = new Extra[] { Extra.mane },
            neck = 1.6f, legLen = 1.4f, bodyLen = 1.25f, girth = 1.05f, headSize = 1.0f,
            tail = TailKind.classic, tailLen = 1.5f, pattern = Pattern.solid, group = AnimalGroup.farm
        },
        [Animal.goat] = new SpeciesProfile {
            aspect = Aspect.quadruped, head = HeadShape.wedge, ears = EarShape.floppy, muzzle = MuzzleShape.blunt,
            legs = LegStyle.hoofed, gait = Gait.walk, extras = new Extra[] { Extra.mane },
            neck = 1.15f, legLen = 0.95f, bodyLen = 1.0f, girth = 0.9f, headSize = 0.92f,
            tail = TailKind.puff, tailLen = 0.4f, pattern = Pattern.solid, group = AnimalGroup.farm
        },
        [Animal.sheepdog] = new SpeciesProfile {
            aspect = Aspect.quadruped, head = HeadShape.round, ears = EarShape.floppy, muzzle = MuzzleShape.soft,
            legs = LegStyle.plantigrade, gait = Gait.scamper, extras = System.Array.Empty<Extra>(),
            neck = 1.05f, legLen = 0.95f, bodyLen = 1.05f, girth = 1.0f, headSize = 1.0f,
            tail = TailKind.classic, tailLen = 0.9f, pattern = Pattern.patches, group = AnimalGroup.farm
        },
        [Animal.donkey] = new SpeciesProfile {
            aspect = Aspect.quadruped, head = HeadShape.@long, ears = EarShape.@long, muzzle = MuzzleShape.@long,
            legs = LegStyle.hoofed, gait = Gait.walk, extras = System.Array.Empty<Extra>(),
            neck = 1.4f, legLen = 1.25f, bodyLen = 1.15f, girth = 0.95f, headSize = 1.05f,
            tail = TailKind.classic, tailLen = 0.8f, pattern = Pattern.solid, group = AnimalGroup.farm
        },
        [Animal.llama] = new SpeciesProfile {
            aspect = Aspect.quadruped, head = HeadShape.@long, ears = EarShape.@long, muzzle = MuzzleShape.blunt,
            legs = LegStyle.plantigrade, gait = Gait.walk, extras = System.Array.Empty<Extra>(),
            neck = 2.0f, legLen = 1.3f, bodyLen = 1.15f, girth = 1.05f, headSize = 0.95f,
            tail = TailKind.puff, tailLen = 0.4f, pattern = Pattern.solid, group = AnimalGroup.farm
        },
        [Animal.camel] = new SpeciesProfile {
            aspect = Aspect.quadruped, head = HeadShape.@long, ears = EarShape.round, muzzle = MuzzleShape.@long,
            legs = LegStyle.hoofed, gait = Gait.walk, extras = new Extra[] { Extra.hump },
            neck = 1.7f, legLen = 1.4f, bodyLen = 1.2f, girth = 1.0f, headSize = 1.0f,
            tail = TailKind.classic, tailLen = 0.7f, pattern = Pattern.solid, group = AnimalGroup.farm
        },
        [Animal.deer] = new SpeciesProfile {
            aspect = Aspect.quadruped, head = HeadShape.wedge, ears = EarShape.pointy, muzzle = MuzzleShape.blunt,
            legs = LegStyle.hoofed, gait = Gait.walk, extras = new Extra[] { Extra.antlers },
            neck = 1.25f, legLen = 1.3f, bodyLen = 1.1f, girth = 0.9f, headSize = 0.95f,
            tail = TailKind.puff, tailLen = 0.35f, pattern = Pattern.spots, group = AnimalGroup.wild
        },
        [Animal.elephant] = new SpeciesProfile {
            aspect = Aspect.quadruped, head = HeadShape.blunt, ears = EarShape.bigEars, muzzle = MuzzleShape.@long,
            legs = LegStyle.hoofed, gait = Gait.walk, extras = new Extra[] { Extra.trunk, Extra.tusks },
            neck = 0.6f, legLen = 1.5f, bodyLen = 1.3f, girth = 1.4f, headSize = 1.15f,
            tail = TailKind.puff, tailLen = 0.35f, pattern = Pattern.solid, group = AnimalGroup.wild
        },
        [Animal.hippo] = new SpeciesProfile {
            aspect = Aspect.quadruped, head = HeadShape.flat, ears = EarShape.round, muzzle = MuzzleShape.blunt,
            legs = LegStyle.plantigrade, gait = Gait.waddle, extras = System.Array.Empty<Extra>(),
            neck = 0.5f, legLen = 0.6f, bodyLen = 1.3f, girth = 1.45f, headSize = 1.2f,
            tail = TailKind.puff, tailLen = 0.3f, pattern = Pattern.solid, group = AnimalGroup.wild
        },
        [Animal.rhino] = new SpeciesProfile {
            aspect = Aspect.quadruped, head = HeadShape.wedge, ears = EarShape.round, muzzle = MuzzleShape.@long,
            legs = LegStyle.hoofed, gait = Gait.walk, extras = System.Array.Empty<Extra>(),
            neck = 0.8f, legLen = 1.1f, bodyLen = 1.25f, girth = 1.35f, headSize = 1.1f,
            tail = TailKind.puff, tailLen = 0.35f, pattern = Pattern.solid, group = AnimalGroup.wild
        },
        [Animal.crocodile] = new SpeciesProfile {
            aspect = Aspect.serpent, head = HeadShape.wedge, ears = EarShape.none, muzzle = MuzzleShape.@long,
            legs = LegStyle.tiny, gait = Gait.slither, extras = new Extra[] { Extra.crest },
            neck = 0.6f, legLen = 1, bodyLen = 1.6f, girth = 0.95f, headSize = 1.05f,
            tail = TailKind.classic, tailLen = 1.6f, pattern = Pattern.belly, group = AnimalGroup.reptile
        },
        [Animal.lizard] = new SpeciesProfile {
            aspect = Aspect.serpent, head = HeadShape.wedge, ears = EarShape.none, muzzle = MuzzleShape.blunt,
            legs = LegStyle.tiny, gait = Gait.slither, extras = System.Array.Empty<Extra>(),
            neck = 0.7f, legLen = 1, bodyLen = 1.15f, girth = 0.8f, headSize = 0.95f,
            tail = TailKind.classic, tailLen = 1.5f, pattern = Pattern.spots, group = AnimalGroup.reptile
        },
        [Animal.snake] = new SpeciesProfile {
            aspect = Aspect.serpent, head = HeadShape.wedge, ears = EarShape.none, muzzle = MuzzleShape.blunt,
            legs = LegStyle.tiny, gait = Gait.slither, extras = System.Array.Empty<Extra>(),
            neck = 0.4f, legLen = 1, bodyLen = 1.4f, girth = 0.75f, headSize = 0.9f,
            tail = TailKind.classic, tailLen = 1.8f, pattern = Pattern.spots, group = AnimalGroup.reptile
        },
        [Animal.lion] = new SpeciesProfile {
            aspect = Aspect.quadruped, head = HeadShape.round, ears = EarShape.round, muzzle = MuzzleShape.soft,
            legs = LegStyle.plantigrade, gait = Gait.walk, extras = new Extra[] { Extra.mane, Extra.ruff },
            neck = 1.0f, legLen = 1.1f, bodyLen = 1.2f, girth = 1.15f, headSize = 1.15f,
            tail = TailKind.classic, tailLen = 1.3f, pattern = Pattern.solid, group = AnimalGroup.wild
        },
        [Animal.tiger] = new SpeciesProfile {
            aspect = Aspect.quadruped, head = HeadShape.round, ears = EarShape.round, muzzle = MuzzleShape.soft,
            legs = LegStyle.plantigrade, gait = Gait.walk, extras = new Extra[] { Extra.ruff },
            neck = 1.0f, legLen = 1.15f, bodyLen = 1.25f, girth = 1.15f, headSize = 1.1f,
            tail = TailKind.classic, tailLen = 1.3f, pattern = Pattern.tabby, group = AnimalGroup.wild
        },
        [Animal.leopard] = new SpeciesProfile {
            aspect = Aspect.quadruped, head = HeadShape.round, ears = EarShape.round, muzzle = MuzzleShape.soft,
            legs = LegStyle.plantigrade, gait = Gait.walk, extras = System.Array.Empty<Extra>(),
            neck = 1.0f, legLen = 1.05f, bodyLen = 1.15f, girth = 1.0f, headSize = 1.05f,
            tail = TailKind.classic, tailLen = 1.2f, pattern = Pattern.spots, group = AnimalGroup.wild
        },
        [Animal.wolf] = new SpeciesProfile {
            aspect = Aspect.quadruped, head = HeadShape.wedge, ears = EarShape.pointy, muzzle = MuzzleShape.@long,
            legs = LegStyle.plantigrade, gait = Gait.walk, extras = System.Array.Empty<Extra>(),
            neck = 1.2f, legLen = 1.15f, bodyLen = 1.2f, girth = 0.95f, headSize = 1.05f,
            tail = TailKind.classic, tailLen = 1.2f, pattern = Pattern.solid, group = AnimalGroup.wild
        },
        [Animal.raccoon] = new SpeciesProfile {
            aspect = Aspect.quadruped, head = HeadShape.wedge, ears = EarShape.round, muzzle = MuzzleShape.blunt,
            legs = LegStyle.plantigrade, gait = Gait.scamper, extras = System.Array.Empty<Extra>(),
            neck = 1.0f, legLen = 0.85f, bodyLen = 1.0f, girth = 1.0f, headSize = 1.0f,
            tail = TailKind.ringed, tailLen = 1.0f, pattern = Pattern.tuxedo, group = AnimalGroup.wild
        },
        [Animal.kangaroo] = new SpeciesProfile {
            aspect = Aspect.quadruped, head = HeadShape.round, ears = EarShape.@long, muzzle = MuzzleShape.blunt,
            legs = LegStyle.digitigrade, gait = Gait.hop, extras = new Extra[] { Extra.pouches },
            neck = 0.9f, legLen = 1.2f, bodyLen = 1.05f, girth = 1.0f, headSize = 0.95f,
            tail = TailKind.classic, tailLen = 1.5f, pattern = Pattern.solid, group = AnimalGroup.wild
        },
        [Animal.koala] = new SpeciesProfile {
            aspect = Aspect.quadruped, head = HeadShape.blunt, ears = EarShape.bigEars, muzzle = MuzzleShape.blunt,
            legs = LegStyle.plantigrade, gait = Gait.scamper, extras = System.Array.Empty<Extra>(),
            neck = 0.6f, legLen = 0.7f, bodyLen = 1.05f, girth = 1.2f, headSize = 1.2f,
            tail = TailKind.puff, tailLen = 0.3f, pattern = Pattern.solid, group = AnimalGroup.wild
        },
        [Animal.sloth] = new SpeciesProfile {
            aspect = Aspect.quadruped, head = HeadShape.round, ears = EarShape.tiny, muzzle = MuzzleShape.blunt,
            legs = LegStyle.plantigrade, gait = Gait.scamper, extras = System.Array.Empty<Extra>(),
            neck = 0.8f, legLen = 0.75f, bodyLen = 1.05f, girth = 1.15f, headSize = 0.95f,
            tail = TailKind.puff, tailLen = 0.3f, pattern = Pattern.solid, group = AnimalGroup.wild
        },
        [Animal.armadillo] = new SpeciesProfile {
            aspect = Aspect.quadruped, head = HeadShape.wedge, ears = EarShape.round, muzzle = MuzzleShape.@long,
            legs = LegStyle.tiny, gait = Gait.scamper, extras = new Extra[] { Extra.shell },
            neck = 0.7f, legLen = 0.6f, bodyLen = 1.2f, girth = 1.2f, headSize = 0.9f,
            tail = TailKind.classic, tailLen = 1.1f, pattern = Pattern.belly, group = AnimalGroup.reptile
        },
        [Animal.mouse] = new SpeciesProfile {
            aspect = Aspect.quadruped, head = HeadShape.round, ears = EarShape.bigEars, muzzle = MuzzleShape.blunt,
            legs = LegStyle.tiny, gait = Gait.scamper, extras = System.Array.Empty<Extra>(),
            neck = 0.8f, legLen = 0.55f, bodyLen = 0.85f, girth = 0.85f, headSize = 1.05f,
            tail = TailKind.classic, tailLen = 1.2f, pattern = Pattern.solid, group = AnimalGroup.small
        },
        [Animal.hamster] = new SpeciesProfile {
            aspect = Aspect.quadruped, head = HeadShape.round, ears = EarShape.round, muzzle = MuzzleShape.blunt,
            legs = LegStyle.tiny, gait = Gait.scamper, extras = System.Array.Empty<Extra>(),
            neck = 0.7f, legLen = 0.5f, bodyLen = 0.9f, girth = 1.05f, headSize = 1.1f,
            tail = TailKind.puff, tailLen = 0.25f, pattern = Pattern.solid, group = AnimalGroup.small
        },
        [Animal.jerboa] = new SpeciesProfile {
            aspect = Aspect.quadruped, head = HeadShape.round, ears = EarShape.bigEars, muzzle = MuzzleShape.blunt,
            legs = LegStyle.digitigrade, gait = Gait.hop, extras = System.Array.Empty<Extra>(),
            neck = 0.7f, legLen = 1.1f, bodyLen = 0.8f, girth = 0.85f, headSize = 1.0f,
            tail = TailKind.classic, tailLen = 1.1f, pattern = Pattern.solid, group = AnimalGroup.small
        },
        [Animal.mole] = new SpeciesProfile {
            aspect = Aspect.quadruped, head = HeadShape.wedge, ears = EarShape.tiny, muzzle = MuzzleShape.@long,
            legs = LegStyle.plantigrade, gait = Gait.scamper, extras = System.Array.Empty<Extra>(),
            neck = 0.6f, legLen = 0.5f, bodyLen = 1.1f, girth = 1.05f, headSize = 0.85f,
            tail = TailKind.puff, tailLen = 0.4f, pattern = Pattern.solid, group = AnimalGroup.small
        },
        [Animal.rabbit] = new SpeciesProfile {
            aspect = Aspect.quadruped, head = HeadShape.round, ears = EarShape.@long, muzzle = MuzzleShape.soft,
            legs = LegStyle.digitigrade, gait = Gait.hop, extras = System.Array.Empty<Extra>(),
            neck = 0.85f, legLen = 0.85f, bodyLen = 0.95f, girth = 1.0f, headSize = 1.0f,
            tail = TailKind.puff, tailLen = 0.3f, pattern = Pattern.solid, group = AnimalGroup.small
        },
        [Animal.duck] = new SpeciesProfile {
            aspect = Aspect.bird, head = HeadShape.round, ears = EarShape.none, muzzle = MuzzleShape.beak,
            legs = LegStyle.plantigrade, gait = Gait.waddle, extras = System.Array.Empty<Extra>(),
            neck = 0.9f, legLen = 0.75f, bodyLen = 1.05f, girth = 1.1f, headSize = 1.0f,
            tail = TailKind.classic, tailLen = 0.7f, pattern = Pattern.solid, group = AnimalGroup.birds
        },
        [Animal.swan] = new SpeciesProfile {
            aspect = Aspect.bird, head = HeadShape.round, ears = EarShape.none, muzzle = MuzzleShape.beak,
            legs = LegStyle.plantigrade, gait = Gait.waddle, extras = System.Array.Empty<Extra>(),
            neck = 2.2f, legLen = 0.8f, bodyLen = 1.05f, girth = 1.0f, headSize = 0.9f,
            tail = TailKind.classic, tailLen = 0.9f, pattern = Pattern.solid, group = AnimalGroup.birds
        },
        [Animal.peacock] = new SpeciesProfile {
            aspect = Aspect.bird, head = HeadShape.round, ears = EarShape.none, muzzle = MuzzleShape.beak,
            legs = LegStyle.plantigrade, gait = Gait.waddle, extras = new Extra[] { Extra.crest },
            neck = 1.1f, legLen = 1.0f, bodyLen = 1.05f, girth = 1.0f, headSize = 0.95f,
            tail = TailKind.classic, tailLen = 1.8f, pattern = Pattern.spots, group = AnimalGroup.birds
        },
        [Animal.parrot] = new SpeciesProfile {
            aspect = Aspect.bird, head = HeadShape.round, ears = EarShape.none, muzzle = MuzzleShape.beak,
            legs = LegStyle.plantigrade, gait = Gait.flutter, extras = new Extra[] { Extra.crest },
            neck = 0.9f, legLen = 0.8f, bodyLen = 0.95f, girth = 1.05f, headSize = 1.05f,
            tail = TailKind.classic, tailLen = 1.4f, pattern = Pattern.spots, group = AnimalGroup.birds
        },
        [Animal.flamingo] = new SpeciesProfile {
            aspect = Aspect.bird, head = HeadShape.round, ears = EarShape.none, muzzle = MuzzleShape.beak,
            legs = LegStyle.plantigrade, gait = Gait.waddle, extras = System.Array.Empty<Extra>(),
            neck = 2.4f, legLen = 1.4f, bodyLen = 0.95f, girth = 0.95f, headSize = 0.85f,
            tail = TailKind.classic, tailLen = 0.6f, pattern = Pattern.solid, group = AnimalGroup.birds
        },
        [Animal.crow] = new SpeciesProfile {
            aspect = Aspect.bird, head = HeadShape.round, ears = EarShape.none, muzzle = MuzzleShape.beak,
            legs = LegStyle.plantigrade, gait = Gait.flutter, extras = System.Array.Empty<Extra>(),
            neck = 1.0f, legLen = 0.9f, bodyLen = 1.0f, girth = 1.0f, headSize = 1.0f,
            tail = TailKind.classic, tailLen = 1.1f, pattern = Pattern.tuxedo, group = AnimalGroup.birds
        },
        [Animal.eagle] = new SpeciesProfile {
            aspect = Aspect.bird, head = HeadShape.round, ears = EarShape.none, muzzle = MuzzleShape.beak,
            legs = LegStyle.plantigrade, gait = Gait.flutter, extras = System.Array.Empty<Extra>(),
            neck = 0.9f, legLen = 1.0f, bodyLen = 1.05f, girth = 1.05f, headSize = 1.05f,
            tail = TailKind.classic, tailLen = 1.1f, pattern = Pattern.solid, group = AnimalGroup.birds
        },
        [Animal.toucan] = new SpeciesProfile {
            aspect = Aspect.bird, head = HeadShape.round, ears = EarShape.none, muzzle = MuzzleShape.beak,
            legs = LegStyle.plantigrade, gait = Gait.flutter, extras = System.Array.Empty<Extra>(),
            neck = 0.85f, legLen = 0.85f, bodyLen = 1.0f, girth = 1.0f, headSize = 1.0f,
            tail = TailKind.classic, tailLen = 0.9f, pattern = Pattern.solid, group = AnimalGroup.birds
        },
        [Animal.ostrich] = new SpeciesProfile {
            aspect = Aspect.bird, head = HeadShape.round, ears = EarShape.tiny, muzzle = MuzzleShape.beak,
            legs = LegStyle.plantigrade, gait = Gait.waddle, extras = System.Array.Empty<Extra>(),
            neck = 2.3f, legLen = 1.8f, bodyLen = 1.05f, girth = 1.15f, headSize = 0.85f,
            tail = TailKind.classic, tailLen = 0.9f, pattern = Pattern.solid, group = AnimalGroup.birds
        },
        [Animal.kiwi] = new SpeciesProfile {
            aspect = Aspect.bird, head = HeadShape.round, ears = EarShape.tiny, muzzle = MuzzleShape.@long,
            legs = LegStyle.plantigrade, gait = Gait.scamper, extras = System.Array.Empty<Extra>(),
            neck = 0.9f, legLen = 0.75f, bodyLen = 1.1f, girth = 1.15f, headSize = 0.9f,
            tail = TailKind.puff, tailLen = 0.25f, pattern = Pattern.solid, group = AnimalGroup.birds
        },
        [Animal.swallow] = new SpeciesProfile {
            aspect = Aspect.bird, head = HeadShape.round, ears = EarShape.none, muzzle = MuzzleShape.beak,
            legs = LegStyle.plantigrade, gait = Gait.flutter, extras = new Extra[] { Extra.forkedTail, Extra.pointedWings },
            neck = 0.85f, legLen = 0.7f, bodyLen = 0.95f, girth = 0.95f, headSize = 0.92f,
            tail = TailKind.classic, tailLen = 1.35f, pattern = Pattern.tuxedo, group = AnimalGroup.birds
        },
        [Animal.koi] = new SpeciesProfile {
            aspect = Aspect.fish, head = HeadShape.round, ears = EarShape.none, muzzle = MuzzleShape.soft,
            legs = LegStyle.tiny, gait = Gait.swim, extras = System.Array.Empty<Extra>(),
            neck = 0.6f, legLen = 1, bodyLen = 1.1f, girth = 1.15f, headSize = 1.0f,
            tail = TailKind.classic, tailLen = 1.3f, pattern = Pattern.spots, group = AnimalGroup.ocean
        },
        [Animal.piranha] = new SpeciesProfile {
            aspect = Aspect.fish, head = HeadShape.wedge, ears = EarShape.none, muzzle = MuzzleShape.blunt,
            legs = LegStyle.tiny, gait = Gait.swim, extras = System.Array.Empty<Extra>(),
            neck = 0.6f, legLen = 1, bodyLen = 0.95f, girth = 1.2f, headSize = 1.05f,
            tail = TailKind.classic, tailLen = 1.0f, pattern = Pattern.belly, group = AnimalGroup.ocean
        },
        [Animal.seahorse] = new SpeciesProfile {
            aspect = Aspect.fish, head = HeadShape.@long, ears = EarShape.none, muzzle = MuzzleShape.@long,
            legs = LegStyle.tiny, gait = Gait.swim, extras = System.Array.Empty<Extra>(),
            neck = 0.5f, legLen = 1, bodyLen = 0.9f, girth = 0.7f, headSize = 0.9f,
            tail = TailKind.classic, tailLen = 1.2f, pattern = Pattern.solid, group = AnimalGroup.ocean
        },
        [Animal.anglerfish] = new SpeciesProfile {
            aspect = Aspect.fish, head = HeadShape.wedge, ears = EarShape.none, muzzle = MuzzleShape.@long,
            legs = LegStyle.tiny, gait = Gait.swim, extras = new Extra[] { Extra.lure },
            neck = 0.6f, legLen = 1, bodyLen = 1.15f, girth = 1.3f, headSize = 1.25f,
            tail = TailKind.classic, tailLen = 1.0f, pattern = Pattern.belly, group = AnimalGroup.ocean
        },
        [Animal.octopus] = new SpeciesProfile {
            aspect = Aspect.cephalopod, head = HeadShape.round, ears = EarShape.none, muzzle = MuzzleShape.soft,
            legs = LegStyle.tiny, gait = Gait.pulse, extras = System.Array.Empty<Extra>(),
            neck = 0.4f, legLen = 1, bodyLen = 0.9f, girth = 1.25f, headSize = 1.15f,
            tail = TailKind.puff, tailLen = 0.2f, pattern = Pattern.spots, group = AnimalGroup.invert
        },
        [Animal.jellyfish] = new SpeciesProfile {
            aspect = Aspect.jelly, head = HeadShape.round, ears = EarShape.none, muzzle = MuzzleShape.none,
            legs = LegStyle.tiny, gait = Gait.pulse, extras = System.Array.Empty<Extra>(),
            neck = 0.3f, legLen = 1, bodyLen = 0.8f, girth = 1.2f, headSize = 1.1f,
            tail = TailKind.puff, tailLen = 0.2f, pattern = Pattern.solid, group = AnimalGroup.invert
        },
        [Animal.spider] = new SpeciesProfile {
            aspect = Aspect.arachnid, head = HeadShape.round, ears = EarShape.none, muzzle = MuzzleShape.none,
            legs = LegStyle.tiny, gait = Gait.scuttle, extras = System.Array.Empty<Extra>(),
            neck = 0.4f, legLen = 1, bodyLen = 0.8f, girth = 1.1f, headSize = 1.0f,
            tail = TailKind.puff, tailLen = 0.2f, pattern = Pattern.spots, group = AnimalGroup.invert
        },
        [Animal.scorpion] = new SpeciesProfile {
            aspect = Aspect.arachnid, head = HeadShape.flat, ears = EarShape.none, muzzle = MuzzleShape.none,
            legs = LegStyle.tiny, gait = Gait.scuttle, extras = new Extra[] { Extra.crest },
            neck = 0.4f, legLen = 1, bodyLen = 1.0f, girth = 1.0f, headSize = 1.0f,
            tail = TailKind.classic, tailLen = 1.6f, pattern = Pattern.solid, group = AnimalGroup.invert
        },
        [Animal.butterfly] = new SpeciesProfile {
            aspect = Aspect.insect, head = HeadShape.round, ears = EarShape.none, muzzle = MuzzleShape.none,
            legs = LegStyle.tiny, gait = Gait.flutter, extras = System.Array.Empty<Extra>(),
            neck = 0.4f, legLen = 1, bodyLen = 0.8f, girth = 0.9f, headSize = 1.0f,
            tail = TailKind.puff, tailLen = 0.2f, pattern = Pattern.spots, group = AnimalGroup.invert
        },
        [Animal.ant] = new SpeciesProfile {
            aspect = Aspect.insect, head = HeadShape.round, ears = EarShape.none, muzzle = MuzzleShape.none,
            legs = LegStyle.tiny, gait = Gait.scuttle, extras = System.Array.Empty<Extra>(),
            neck = 0.4f, legLen = 1, bodyLen = 0.8f, girth = 0.8f, headSize = 0.95f,
            tail = TailKind.puff, tailLen = 0.2f, pattern = Pattern.solid, group = AnimalGroup.invert
        },
        [Animal.lobster] = new SpeciesProfile {
            aspect = Aspect.arachnid, head = HeadShape.wedge, ears = EarShape.none, muzzle = MuzzleShape.blunt,
            legs = LegStyle.tiny, gait = Gait.scuttle, extras = System.Array.Empty<Extra>(),
            neck = 0.4f, legLen = 1, bodyLen = 1.3f, girth = 1.05f, headSize = 1.0f,
            tail = TailKind.classic, tailLen = 1.4f, pattern = Pattern.solid, group = AnimalGroup.invert
        },
    };
}
