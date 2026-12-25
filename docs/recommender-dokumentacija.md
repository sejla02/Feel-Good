# Sistem preporuke

Feel Good preporučuje treninge i planove ishrane pomoću **content-based filtering**
pristupa: osobine sadržaja porede se s profilom i ponašanjem člana. Ocjene i broj
upisanih članova služe samo kao mali dodatak i kao zamjena kada o članu nema podataka.

## Gdje je u kodu

| Dio | Datoteka |
| --- | --- |
| Računanje bodova (`Recommender.Rank`) | `backend/src/FeelGood.Application/Recommendations.cs` |
| Prikupljanje podataka iz baze | `backend/src/FeelGood.Infrastructure/RecommendationStore.cs` |
| API (`/api/me/recommendations`) | `backend/src/FeelGood.API/Controllers/RecommendationsController.cs` |
| Prikaz u mobilnoj aplikaciji | `clients/feel_good_client/lib/recommendations_page.dart` i `home_page.dart` |
| Vrste i ciljevi iz šifarnika | `backend/src/FeelGood.Infrastructure/ReferenceStore.cs` |
| Testovi | `backend/tests/FeelGood.Tests/RecommendationTests.cs` |

## Kako radi

1. Uzima se objavljeni sadržaj. Izostavlja se ono što član već prati i ono što je
   ocijenio ocjenom 1 ili 2.
2. Za svaki sadržaj sabiraju se bodovi iz tabele ispod.
3. Treninzi i planovi ishrane rangiraju se odvojeno i prikazuje se po nekoliko
   najboljih iz svake grupe (početno tri).
4. Uz svaku preporuku ispisuju se najviše dva razloga koja su donijela najviše bodova.

| Signal | Najviše bodova | Kako se računa |
| --- | --- | --- |
| Interesi | 3 | Riječi koje je član upisao traže se u nazivu, opisu, vrsti i cilju. Tri podudaranja daju pun broj bodova. Dopuštaju se različiti nastavci („snaga“, „snage“) i slova bez kvačica. |
| Cilj | 3 | Cilj iz profila jednak je cilju sadržaja. |
| Aktivnosti | 2 | Udio iste vrste među treninzima iz posljednjih 90 dana i programima koje član prati ili je završio. |
| Vlastite ocjene | 1,5 | Prosjek članovih ocjena za druge sadržaje iste vrste. Ocjena 5 dodaje, a ocjena 1 oduzima bodove. |
| BMI | 1,5 | Računa se iz posljednje težine, samo za punoljetne članove. Kod BMI 25 i više prednost imaju ciljevi i vrste označeni „Preporuči uz povišen BMI“ (početno mršavljenje, kardio i mobilnost). Ispod 18,5 prednost imaju oni označeni „Preporuči uz nizak BMI“ (početno mišićna masa i snaga) i kaloričniji planovi, a mršavljenje gubi bodove. |
| Nivo iskustva | 1 | Do 9 zabilježenih treninga početni, do 39 srednji, preko toga napredni. |
| Popularnost | 0,5 | 70 % prosječna ocjena, 30 % broj upisanih. Nekoliko glasova malo mijenja rezultat. |

## Kada nema podataka

Novi član nema interese, cilj, aktivnosti ni ocjene, pa ostaje samo popularnost.
Tada vidi najbolje ocijenjen i najpraćeniji sadržaj, uz obrazloženje
„Prosječna ocjena …“ ili „Popularno među članovima …“.

## Upravljanje

Administrator u **Postavkama** uključuje i isključuje preporuke, određuje broj
preporuka i mijenja najveći broj bodova za svaki signal. Vrijednost 0 isključuje
signal. U **Šifarnicima** dodaje vrste i ciljeve i određuje kako utiču na preporuke
prema BMI-ju, bez izmjene koda. Vrsta „Ostalo“ ne ulazi u poređenje. Ocjene sakrivene u **Ocjenama** ne ulaze u prosjek.

## Primjer

Član ima cilj „Smanjiti težinu“, BMI 27 i zabilježena četiri treninga, sva kardio.
Za objavljeni kardio trening početnog nivoa s istim ciljem dobija:

| Signal | Bodovi |
| --- | --- |
| Cilj | 3 |
| Aktivnosti (4 od 4) | 2 |
| BMI | 1,5 |
| Nivo iskustva | 1 |
| Popularnost (još nema ocjena ni upisanih) | 0,175 |
| **Ukupno** | **7,675** |

Prikazano obrazloženje: „Odgovara vašem cilju: Smanjiti težinu. Slično treninzima
koje radite: Kardio.“
