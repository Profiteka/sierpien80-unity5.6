# Rejestr zasobów

## Zużycie limitów

Wersja Unity nie użyła żadnego generatora. Korzysta z pięciu dźwięków zrobionych wcześniej dla Wersji B.

| Rodzaj | Generator | Zużyto razem | Limit |
| --- | --- | --- | --- |
| Obrazy i tekstury | GPT Image 2.6 przez Higgsfield | 0 | 6 |
| Modele 3D | Meshy przez Higgsfield | 0 | 6 |
| Dźwięki tła i efekty | ElevenLabs | 5 | 6 |

## Zasoby z generatorów

Wszystkie dźwięki powstały generatorem ElevenLabs, model `eleven_text_to_sound_v3`. W tej wersji są zapisane jako WAV, bo pętla w MP3 ma słyszalną przerwę. Pętle są rozdzielone na kanał lewy i prawy (`_l`, `_p`).

| Plik w `Assets/Sierpien80/Resources/Dzwieki/` | Prompt | Data | Identyfikator zadania |
| --- | --- | --- | --- |
| `tlo/praca_*` | Busy shipyard heard from high above: many hammers striking large steel hull plates, clanking metal echoing outdoors, faint grinding and low machinery hum, steady, no voices, no music | 25.12.2026 | `rxQSIGvrZYNvzLslP4NF` |
| `odglos/syrena` | Old electric industrial siren on a shipyard crane, slow rise to a steady mid-pitched wail, long hold, then slowly winding down, distant, outdoors, soft echo, no voices | 25.12.2026 | `1sV1pDUX9FVRxtCZLTgb` |
| `tlo/pochod_*` | Hundreds of workers walking together in heavy boots on concrete, continuous unsynchronized footsteps of a huge crowd, low indistinct murmur, wide open outdoor space, no shouting, no clear words, no music | 25.12.2026 | `jMEHQaGFdyn0wT60A1iM` |
| `odglos/glosnik` | Distant horn loudspeaker across a huge industrial yard, muffled garbled male mumbling, completely unintelligible, no words, heavy echo and slapback between buildings | 25.12.2026 | `uNiLdThZHLYnYtGbbOO4` |
| `tlo/szmer_*` | Calm summer evening outdoors, several hundred people waiting together on a paved square, low soft murmur of many quiet conversations all around, indistinct, no clear words, now and then shuffling footsteps on concrete, no shouting, no laughter, no applause, no traffic, no music, steady and even | 26.12.2026 | `cxXpFnoZ1G09AirOJuFY` |

## Wspólne nagrania mowy

Dziewiętnaście plików w `Dzwieki/mowa/`, te same co w obu wersjach porównawczych.

## Zasoby własne, tworzone w kodzie

Nie zużywają limitów.

| Co | Gdzie | Jak powstało |
| --- | --- | --- |
| Bryły obu scen z policzonym światłem, zacienieniem zakamarków i cieniami | `Resources/Dane/zuraw.bytes`, `brama.bytes` | Geometria i światło policzone w kodzie na podstawie brył Wersji B, z gładszymi krawędziami i nowym dalszym planem |
| Ludzie: 28 postaci, 19 kości, 43 ruchy | `Resources/Dane/` | Bryły i ruchy z kodu |
| 16 materiałów: farba, stal, beton, tynk, cegła, drewno, dach, asfalt, tkanina, papier, guma, szkło, liście, blacha falista, fasada, kadłub | `Resources/Materialy/mat_*` | Tekstury z szumu proceduralnego: kolor, wypukłości, połysk, brud i zacienienie |
| Szum chmur, brudu i odblasków wody, szum fal | `Resources/Materialy/szum_*` | Szum proceduralny |
| Napisy, tablice i przyciski | `Resources/Rysunki/` | Obrazki narysowane z tekstów z `03_SCENY.md` |
| Uderzenia młotów, silniki żurawia, wiatr, szelest papieru, stuk ładunku, brzmienie megafonu | `Resources/Dzwieki/` | Dźwięk syntetyzowany i filtry |
| Morze, niebo, mgła, szkło, gałki dźwigni | `Resources/Shadery/`, `Kod/` | Kod |

## Biblioteki na otwartych licencjach

| Co | Źródło | Licencja |
| --- | --- | --- |
| Siatka i szkielet dłoni, `Resources/Dane/dlonie.bytes` | Model `generic-hand` z pakietu `@webxr-input-profiles/assets` | MIT, `docs/licencje/` |
| Kroje Inter i Barlow Condensed w napisach | Pakiety `@fontsource-variable/inter` i `@fontsource/barlow-condensed` | SIL Open Font License 1.1, `docs/licencje/` |
