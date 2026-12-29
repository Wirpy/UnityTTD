using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>
    /// Names for towns, made up by us in the manner of several languages: a language's short list
    /// first, then pieces put together, then those again with a word in front.
    /// </summary>
    public static class TownNames
    {
        private sealed class Language
        {
            public string Id;
            public string Name;
            public string[] Whole = new string[0];
            public string[] Starts;
            public string[] Ends;
            /// <summary>Words that go in front, for maps with more towns than the pieces make.</summary>
            public string[] Before;
        }

        private static string[] Words(string list) => list.Split(',');

        private static readonly Language[] All =
        {
            new Language
            {
                Id = "english", Name = "English",
                Whole = Words("Norby,Suthwick,Aldham,Birchford,Coldbrook,Dunmere,Elmstead,Fairholm,Grimsby Edge,Hartwell,Ivybridge,Kettleby"),
                Starts = Words("Ash,Bram,Carl,Deep,Fern,Glen,Hazel,King,Lang,Marl,Oak,Pen,Raven,Stan,Thorn,Wether,Whit,Wind,Wolf,Yar"),
                Ends = Words("bury,by,cote,dale,field,ford,ham,ley,mouth,stead,ton,wick,worth"),
                Before = Words("Upper ,Lower ,Little ,Great ,New ,Old ,North ,South ,East ,West ,Market ,Long "),
            },
            new Language
            {
                Id = "french", Name = "French",
                Starts = Words("Beau,Bel,Belle,Bois,Bon,Chante,Château,Clair,Font,Mont,Neuf,Roche,Roque,Val,Vieux,Ville,Saint-Aubin-,Grand,Haut,Pierre"),
                Ends = Words("mont,ville,val,fort,champ,court,lieu,pré,fontaine,roche,rive,bourg,vigne"),
                Before = Words("Petit-,Nouveau ,Les Bas de ,Les Hauts de ,La Croix de ,Le Pont de ,Notre-Dame de ,Le Clos de "),
            },
            new Language
            {
                Id = "german", Name = "German",
                Starts = Words("Alt,Berg,Birken,Buchen,Eichen,Falken,Grün,Hain,Hoch,Kirch,Linden,Mühl,Neu,Ober,Rosen,Schön,Stein,Tannen,Wald,Weiden"),
                Ends = Words("au,bach,berg,brück,burg,dorf,feld,hausen,heim,hof,stadt,tal,weiler"),
                Before = Words("Bad ,Klein ,Groß ,Sankt ,Unter-,Nieder-,Markt ,Hinter-"),
            },
            new Language
            {
                Id = "swedish", Name = "Swedish",
                Starts = Words("Al,Asp,Berg,Björk,Ek,Falk,Gran,Hammar,Hed,Kvarn,Lind,Lund,Malm,Norr,Sjö,Ström,Söder,Sol,Tall,Vik"),
                Ends = Words("by,berga,borg,bro,dal,fors,holm,köping,näs,sele,stad,torp,vik"),
                Before = Words("Gamla ,Nya ,Lilla ,Stora ,Övre ,Nedre ,Norra ,Södra ,Östra ,Västra "),
            },
            new Language
            {
                Id = "norwegian", Name = "Norwegian",
                Starts = Words("Bjørk,Bratt,Eik,Elv,Fjell,Gran,Haug,Kirk,Kvern,Lang,Li,Lyng,Myr,Nord,Ås,Sand,Sol,Stein,Sør,Ulv"),
                Ends = Words("bakken,berg,by,dal,fjord,foss,heim,holm,nes,rud,stad,strand,vik"),
                Before = Words("Gamle ,Nye ,Lille ,Store ,Øvre ,Nedre ,Nordre ,Søndre "),
            },
            new Language
            {
                Id = "danish", Name = "Danish",
                Starts = Words("Bjerg,Bøge,Ege,Elle,Frede,Hassel,Hede,Hjort,Kirke,Lind,Møl,Nør,Rosen,Skov,Stor,Sønder,Sø,Vester,Øster,Ørne"),
                Ends = Words("by,borg,bro,dal,drup,holm,høj,købing,lev,lund,mark,sted,strup"),
                Before = Words("Gammel ,Ny ,Lille ,Store ,Øvre ,Nedre ,Nørre ,Sønder "),
            },
            new Language
            {
                Id = "finnish", Name = "Finnish",
                Starts = Words("Haapa,Honka,Joki,Järvi,Kallio,Kangas,Kivi,Koivu,Korpi,Kuusi,Lahti,Lepo,Metsä,Mäki,Niemi,Pelto,Ranta,Salmi,Suo,Vaahtera"),
                Ends = Words("harju,joki,järvi,koski,kylä,lahti,la,mäki,niemi,pää,ranta,saari,vaara"),
                Before = Words("Vanha ,Uusi ,Pikku ,Iso ,Ylä-,Ala-,Pohjois-,Etelä-,Itä-,Länsi-"),
            },
            new Language
            {
                Id = "dutch", Name = "Dutch",
                Starts = Words("Aal,Berken,Beuken,Dijk,Duin,Eik,Essen,Haren,Heide,Hoog,Kerk,Linden,Meer,Molen,Rijn,Roos,Veen,Water,Wilgen,Zand"),
                Ends = Words("beek,berg,broek,brug,dam,dijk,dorp,drecht,hout,huizen,kerke,veld,woude"),
                Before = Words("Oud-,Nieuw-,Klein-,Groot-,Boven-,Neder-,Noord-,Zuid-,Oost-,West-"),
            },
            new Language
            {
                Id = "italian", Name = "Italian",
                Starts = Words("Acqua,Bel,Borgo,Campo,Casa,Castel,Colle,Fonte,Monte,Poggio,Ponte,Porto,Rocca,Sasso,Selva,Serra,Torre,Val,Villa,Villanova "),
                Ends = Words("bella,franca,alta,rossa,nuova,vecchia,verde,fiorita,chiara,marina,serena,forte,grande"),
                Before = Words("San Pietro di ,Santa Lucia di ,Borgo di ,Piana di ,Pieve di ,Il Piano di ,Rocca di ,Ponte di "),
            },
            new Language
            {
                Id = "spanish", Name = "Spanish",
                Starts = Words("Agua,Alta,Buena,Campo,Casa,Cerro,Fuente,Monte,Nava,Peña,Piedra,Pinar ,Puente,Río,Torre,Valle,Villa,Vista,Soto,Arroyo"),
                Ends = Words("alta,blanca,bella,clara,fría,hermosa,nueva,seca,verde,vieja,mayor,real,luenga"),
                Before = Words("San Juan de ,Santa Ana de ,Los Altos de ,La Venta de ,El Molino de ,Las Eras de "),
            },
        };

        /// <summary>The ids of the languages, as the townNames setting takes them.</summary>
        public static readonly string[] Languages = Array.ConvertAll(All, l => l.Id);
        /// <summary>What to call them, in the same order.</summary>
        public static readonly string[] LanguageNames = Array.ConvertAll(All, l => l.Name);

        /// <summary>A name none of these towns has. The next function gives a number below the one it gets.</summary>
        internal static string Pick(IReadOnlyList<Town> towns, Func<int, int> next, string language)
        {
            var taken = new HashSet<string>();
            foreach (var town in towns) taken.Add(town.Name);
            var from = All[Math.Max(0, Array.IndexOf(Languages, language))];

            if (from.Whole.Length > 0)
            {
                int start = next(from.Whole.Length);
                for (int i = 0; i < from.Whole.Length; i++)
                {
                    var name = from.Whole[(start + i) % from.Whole.Length];
                    if (!taken.Contains(name)) return name;
                }
            }

            int count = from.Starts.Length * from.Ends.Length;
            int first = next(count);
            // The pieces alone, then with each word in front of them.
            for (int word = -1; word < from.Before.Length; word++)
            {
                for (int i = 0; i < count; i++)
                {
                    int at = (first + i) % count;
                    var name = (word < 0 ? "" : from.Before[word]) + from.Starts[at / from.Ends.Length] + from.Ends[at % from.Ends.Length];
                    if (!taken.Contains(name)) return name;
                }
            }
            return $"Town {towns.Count + 1}";
        }
    }
}
