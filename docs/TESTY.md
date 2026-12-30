# Testy

Wpisujemy tu tylko to, co zostało naprawdę uruchomione, i mówimy gdzie.

## Próba automatyczna

„Przejdź obie sceny samodzielnie” z menu „Sierpień 80” gra całą aplikację bez gogli. Udaje gracza: rusza dźwigniami, pyta ludzi, podaje paczkę i naciska przyciski. Sprawdza przy tym:

- czy obie sceny dają się przejść od ekranu startowego do ostatniej planszy,
- czy padły wszystkie kwestie,
- czy oczy zaczynają na 1,40 m (ekran startowy), 1,20 m (żuraw) i 1,65 m (brama), gdy gracz siedzi i gdy stoi,
- czy przy dwóch i więcej przyciskach „Dalej” albo „Zakończ” jest po prawej,
- czy w dzienniku nie ma błędów.

Wynik trafia do `Raport/proba.txt`, a zdjęcia każdego etapu do `Raport/obraz`.

## Wyniki

| Data | Gdzie | Co sprawdzono | Wynik |
| --- | --- | --- | --- |
| 30.12.2026 | Kod gry uruchomiony poza Unity | Przejście obu scen na siedząco i na stojąco | Obie sceny dochodzą do końca, 19 z 19 kwestii, wysokości oczu i kolejność przycisków poprawne |
| 30.12.2026 | Kod gry uruchomiony poza Unity, z udawanymi goglami | Gogle podają położenie głowy z opóźnieniem do 7 sekund, przesuwają punkt odniesienia tuż po starcie albo w trakcie sceny, wyśrodkowanie widoku, szybkie ruchy głowy i zacięcia obrazu, brak sygnału z czujnika założenia gogli, brak sygnału o pierwszym planie, zdjęcie gogli, otwarcie menu | Oczy w każdej scenie wracają na swoją wysokość. Szybkie ruchy głowy niczego nie przestawiają. Gra rusza także bez tych sygnałów, a zdjęcie gogli i menu ją zatrzymują |
| 30.12.2026 | Gotowe APK rozebrane poza Unity, bez uruchamiania | Programy obrazu, ustawienia gogli i dźwięki, które naprawdę trafiły do pliku | Każdy z 10 programów obrazu ma odmianę dla obu oczu naraz. Jest 19 nagrań mowy i 40 efektów, porównane ze źródłami są zgodne; wiatru nie udało się odkodować, zgadza się jego nazwa i długość. Ustawienia: obraz dla obu oczu naraz, ostrość większa na środku pola widzenia, kontrolery Touch, Touch Plus i Touch Pro |
| 30.12.2026 | Programy obrazu uruchomione poza Unity z liczbami 16-bitowymi, takimi jak w układzie graficznym gogli | 13 widoków: ekran startowy, kabina, widok z żurawia i brama, w trzech z nich także mapa cieni odczytana z taką dokładnością | Różnice niewidoczne: średnio najwyżej 0,4 z 255 stopni jasności. To przybliżenie na pojedynczych klatkach, obraz w ruchu trzeba zobaczyć w goglach |
| 30.12.2026 | Unity 6000.7.1f1 na komputerze, bez gogli | Próba automatyczna: obie sceny w obu kolejnościach, gracz siedzi (głowa na 1,12 m, obrócona o 35°) i stoi (1,71 m, obrócona o −100°) | DOBRZE, 0 błędów w dzienniku. Oczy 1,400 m na starcie, 1,200 m w kabinie i 1,650 m przy bramie. „Dalej” i „Zakończ” 0,33 m na prawo od „Jeszcze raz”. Ładunek stoi na podporach, paczka oddana |
| 30.12.2026 | Unity 6000.7.1f1 na komputerze, bez gogli | Obciążenie obrazu w tej samej próbie | 30–58 rysowań i 418–646 tysięcy trójkątów na klatkę, ekran startowy 10 rysowań |
| 30.12.2026 | Unity 6000.7.1f1 na komputerze | Budowa końcowego APK i ta sama próba automatyczna po niej | Budowa bez błędów, plik 69 903 823 bajty. Próba: DOBRZE, 0 błędów |

## Czego jeszcze nie sprawdzono

- Uruchomienia APK w goglach oraz płynności, wygody i czytelności w goglach.
- Sterowania prawdziwymi kontrolerami.
- Brzmienia i głośności w goglach.
- Pracy przez kilka godzin bez przerwy, na przykład w muzeum.
