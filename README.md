# Sierpień 80 – demo, wersja Unity

Aplikacja VR na gogle Meta Quest. Zwiedzający przez kilka minut jest uczestnikiem strajku w Stoczni Gdańskiej w sierpniu 1980 r. Aplikacja ma dwie sceny: kabinę żurawia o świcie 14 sierpnia i plac przed bramą nr 2 wieczorem 27 sierpnia. Działa bez internetu.

Powstała z Wersji B, która działała w przeglądarce. Teksty, fakty, nagrania i przebieg scen są te same. Nowe są wygląd, stała wysokość oczu, dłonie zamiast kontrolerów i układ przycisków. Szczegóły opisuje [docs/DECYZJE.md](docs/DECYZJE.md).

## Instalacja w goglach i obsługa

Instrukcja dla osoby, która uruchamia aplikację w muzeum, jest w [docs/INSTRUKCJA.md](docs/INSTRUKCJA.md).

## Budowanie

Potrzebne jest Unity 6.7 LTS (6000.7.1f1) z modułami Android Build Support, OpenJDK i Android SDK & NDK Tools.

1. Otwórz folder projektu w Unity Hub.
2. Z menu „Sierpień 80” wybierz „Zbuduj APK na gogle”.
3. Gotowy plik to `Budowa/Sierpien80.apk` w folderze projektu.

| Polecenie w menu „Sierpień 80” | Co robi |
| --- | --- |
| Zbuduj APK na gogle | Buduje aplikację |
| Zbuduj APK do prób | Buduje szybszą odmianę z dziennikiem i pomiarami |
| Przejdź obie sceny samodzielnie | Przechodzi całą grę bez gogli, robi zdjęcia i zapisuje wynik w `Raport/proba.txt` |
| Ustaw projekt od nowa | Przywraca ustawienia OpenXR, Androida i scenę startową |

## Gdzie co jest

| Folder | Zawartość |
| --- | --- |
| `Assets/Sierpien80/Kod` | Kod aplikacji: `Aplikacja` (start, sceny, pomiary), `Gracz` (głowa, dłonie, wysokość oczu), `Zuraw`, `Brama`, `Ludzie`, `Obraz` |
| `Assets/Sierpien80/Edytor` | Ustawienia projektu, wczytywanie zasobów, budowanie, próby |
| `Assets/Sierpien80/Pomocnik` | Wykonuje polecenia z pliku `Raport/polecenie.txt`, gdy projekt jest otwarty |
| `Assets/Sierpien80/Resources` | Bryły ze światłem, materiały, napisy, dźwięki i shadery |
| `docs` | Decyzje, zasoby, fakty, pytania do konsultanta, instrukcja, testy |

## Dokumenty

- [Decyzje i założenia](docs/DECYZJE.md)
- [Testy](docs/TESTY.md)
- [Fakty użyte w aplikacji](docs/FAKTY_UZYTE.md)
- [Pytania do konsultanta historycznego](docs/DO_KONSULTANTA.md)
- [Rejestr zasobów](docs/ZASOBY.md)
