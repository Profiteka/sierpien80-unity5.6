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

## Czego jeszcze nie sprawdzono

- Płynności, wygody i czytelności w goglach.
- Brzmienia i głośności w goglach.
- Pracy przez kilka godzin bez przerwy, na przykład w muzeum.
