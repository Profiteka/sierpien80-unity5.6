# Decyzje i założenia

Decyzje podjęte przy przenoszeniu „Sierpnia 80” do Unity (30 grudnia 2026 r.). Decyzje z wcześniejszych etapów zostają w Wersji B.

## Lista zmian

| Nr | Życzenie | Jak jest zrobione |
| --- | --- | --- |
| U-01 | „Dalej” zawsze po prawej stronie | Gdy przyciski są dwa lub więcej, „Dalej” jest ostatni z prawej. Na planszy sceny 2 nie ma „Dalej”, więc po prawej jest „Zakończ” |
| U-02 | Stała wysokość startowa bez względu na to, czy ktoś siedzi, czy stoi | Aplikacja nie bierze wysokości gogli nad podłogą. Oczy gracza zaczynają na 1,40 m na ekranie startowym, 1,20 m w kabinie (siedząc) i 1,65 m pod bramą (stojąc). Ruchy głowy działają normalnie. Ustawienie powtarza się przy każdej scenie, po „Jeszcze raz”, po ponownym założeniu gogli, po wyśrodkowaniu widoku i wtedy, gdy gogle spóźnią się z podaniem położenia głowy albo same przesuną swój punkt odniesienia, na przykład tuż po starcie |
| U-03 | Dłonie zamiast kontrolerów | Gracz trzyma kontrolery, ale widzi dłonie: zaciśnięte na gałkach dźwigni, na sznurku paczki albo wskazujące. Śledzenie dłoni bez kontrolerów nie było zamówione |
| U-04 | Mniej „blokowatości” | Ścięte i zaokrąglone krawędzie, więcej ścianek, gładkie dłonie, gałki, kaski, głowy i ubrania ludzi widzianych z bliska, wypukłości na materiałach |
| U-05 | Rozwinięte widoki | Z żurawia: morze z falami i odbiciem słońca, chmury, statki, dalsze hale, żurawie, zbiorniki, kominy i bloki. Spod bramy: chmury o zmierzchu, bloki z zapalonymi oknami, drzewa, hale, statek i żurawie za bramą |
| U-06 | Klimat 1980 r., bez sterylnej czystości | Rdza, odpryski farby, zacieki, kurz, kałuże, popękane płyty, łuszczący się tynk |

## Techniki z listy

Wszystkie dziesięć ma swoje miejsce w aplikacji. Gogle rysują obraz 72 razy na sekundę dla dwojga oczu, więc część technik działa w tańszej odmianie. Nazywamy to wprost.

| Technika | Gdzie | Pełna wersja czy tańsza |
| --- | --- | --- |
| Procedural Noise | Chmury, fale, brud, rdza, wszystkie tekstury materiałów | Pełna. Tekstury policzone wcześniej, składanie na żywo |
| Normal Mapping | Wszystkie materiały | Pełna |
| Roughness Map | Wszystkie materiały, mokre miejsca i kałuże | Pełna |
| Ambient Occlusion | Zakamarki brył i ziemia przy ścianach | Policzone wcześniej i zapisane w bryłach, nie liczone na żywo |
| Soft Directional Shadows | Cienie słońca na placu, w kabinie i pod bramą | Miękkie cienie nieruchomych brył policzone wcześniej. Ludzie i ładunek mają cienie uproszczone |
| Subsurface Scattering | Dłonie, twarze, liście, płatki, papier | Tańsza odmiana: światło zawinięte za krawędź i czerwony odcień skóry, bez prawdziwego rozpraszania |
| Planar Reflection | Morze i kałuże | Odbicie rysowane raz na etap sceny, a nie w każdej klatce. Ludzie w ruchu się nie odbijają |
| Water Caustics | Kadłub, nabrzeże i podpory nad wodą | Ruchomy wzór świetlny nakładany na bryły, bez liczenia załamania światła |
| Fresnel Rim Light | Krawędzie dłoni, ludzi, metalu i szkła, woda | Pełna |
| Volumetric Fog | Mgła gęstniejąca przy ziemi i nad wodą, snopy światła latarni | Mgła liczona wzorem i stożki światła, bez liczenia objętości |

## Założenia

| Nr | Założenie | Powód |
| --- | --- | --- |
| U-07 | Kabina i stocznia stoją, a obraca się tylko wysięgnik z ładunkiem | Obracanie świata wokół gracza wywołało nudności w teście z 25 grudnia |
| U-08 | Ekran startowy jest w goglach. Prowadzą do niego „Zakończ” i „Wróć do ekranu startowego” | W muzeum nie ma przeglądarki. Teksty ekranu pochodzą ze strony startowej Wersji B |
| U-09 | Po zdjęciu gogli scena się zatrzymuje. Po 20 sekundach wraca ekran startowy dla następnej osoby | Zwiedzający oddają gogle jeden po drugim |
| U-10 | Napisy i polecenia nadal mówią „kontroler” | Teksty zostają co do słowa, a gracz naprawdę trzyma kontrolery |
| U-11 | Dalsze budynki, statki i drzewa są umowne, bez napisów i bez rozpoznawalnych obiektów | Karta faktów ich nie opisuje. Pytania są w `DO_KONSULTANTA.md` (K-03, K-22, K-23) |
| U-12 | Ramy na bramie zostają puste, twarze bez rysów | Tak jak w Wersji B: bez czytelnych portretów i obrazów religijnych |
| U-13 | Dźwięk ma kierunek lewo–prawo i odległość, bez dźwięku przestrzennego liczonego dla kształtu ucha | Unity nie ma tego w standardzie, a dodatkowa wtyczka to kolejny składnik do utrzymania w muzeum |
| U-14 | Aplikacja używa standardu OpenXR bez dodatków producenta gogli | Jedno APK jest przeznaczone na Quest 2, 3, 3S i Pro. Model gogli w muzeum nie jest jeszcze znany |
| U-15 | Odświeżanie 72 Hz, wygładzanie krawędzi 4×, brzeg obrazu rysowany mniej dokładnie | Zapas mocy na dłuższą pracę bez przegrzania |
| U-16 | Cały świat powstaje w kodzie z plików `Resources/Dane`. Scena w Unity jest prawie pusta | Każdą zmianę widać w historii repozytorium |
| U-17 | Gdy klatek jest za mało, aplikacja sama upraszcza obraz: najpierw brzegi pola widzenia, potem rozdzielczość do 90%, a na końcu do 80% | Gogle w muzeum mogą być słabsze niż Quest 3. Do dokładniejszego obrazu nie wraca przed ponownym uruchomieniem, żeby nic nie migało |
| U-18 | Aplikacja nie prosi o internet ani o śledzenie wzroku | Niczego nie wysyła i nie mierzy wzroku. Wtyczka OpenXR dodawała oba uprawnienia sama, a śledzenie wzroku jako wymagane, choć ma je tylko Quest Pro |
