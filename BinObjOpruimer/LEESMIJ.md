# Bin en Obj Opruimer

Aparte Windows Forms-applicatie in C# voor .NET Framework 4.8.

## Openen in Visual Studio 2022

1. Installeer de workload **.NET desktop development** en het **.NET Framework 4.8 targeting pack**.
2. Open `BinObjOpruimer.sln`.
3. Kies **Build > Build Solution** en start met **F5** of **Ctrl+F5**.

Geen externe NuGet-packages nodig. Microsoft.VisualBasic is een frameworkreferentie voor het gebruik van de Windows-Prullenbak; de applicatiecode is volledig C#.

## Gebruik

1. Kies een hoofdmap, bijvoorbeeld de map waarin je solutions staan.
2. Kies **bin**, **obj** of beide en klik **Doorzoeken**.
3. Tijdens het zoeken zie je een bewegende voortgangsbalk, de huidige map en aantallen. De balk is een activiteitindicator; er is geen vooraf bekend totaal voor een percentage. Resultaten verschijnen tijdens de zoekactie.
4. Controleer de kandidaten. Ze zijn standaard aangevinkt. Gebruik eventueel **Alles selecteren** of **Selectie wissen**.
5. Klik **Naar Prullenbak** en bevestig het aantal mappen.

Alleen mappen met exact de naam `bin` of `obj` worden aangeboden, zonder onderscheid tussen hoofdletters en kleine letters. `binary`, `object` en soortgelijke namen blijven buiten de selectie. De gekozen hoofdmap zelf wordt nooit verwijderd, ook niet als die `bin` of `obj` heet.

Een gevonden geselecteerd maptype wordt niet verder doorzocht: eventuele geneste bin/obj-mappen zitten al in de inhoud van die kandidaat. Het filter kijkt uitsluitend naar de mapnaam, niet naar de aanwezigheid van een C#-project: controleer daarom de lijst.

## Verwijderen en annuleren

- De hele geselecteerde map inclusief bestanden en submappen wordt verwerkt.
- De app vraagt de Windows-shell om naar de Prullenbak te verplaatsen. Windows kan eigen bevestigingen of waarschuwingen tonen. Op onder meer netwerkschijven, of bij te grote items, kan Windows aangeven dat alleen definitief verwijderen mogelijk is. Annuleer dat Windows-dialoogvenster als je dat niet wilt.
- De app heeft geen aparte knop of automatische terugval voor definitief verwijderen.
- **Annuleren** stopt het zoeken of stopt vóór de volgende verwijderbewerking. Een lopende Windows-shellbewerking annuleer je in het Windows-dialoogvenster. Eerdere wijzigingen worden niet teruggedraaid; een shellbewerking kan gedeeltelijk zijn uitgevoerd.
- Herstel recyclebare items via de Windows-Prullenbak.
- Sluit programma's en stop builds die de mappen gebruiken. Bestanden in gebruik en ontbrekende rechten kunnen fouten of gedeeltelijke verwijdering veroorzaken. Raadpleeg de statuskolom en zoek opnieuw als de inhoud ondertussen verandert.
- Junctions en symbolische koppelingen worden niet gevolgd tijdens het zoeken. Een kandidaat met zo'n koppeling in de inhoud wordt vóór verwijderen geweigerd. Paden en bovenliggende mappen worden opnieuw gecontroleerd. De controles vergrendelen de mappenstructuur niet tegen gelijktijdige wijzigingen door andere processen.
- Tijdens zoeken kun je de selectie niet wijzigen; na afronden kan dat wel. Na annuleren van een zoekactie moet je opnieuw zoeken voordat verwijderen beschikbaar wordt.
- Het onderste log toont maximaal 1000 meldingen. Het meldingentotaal kan hoger zijn.

## Validatie en handmatige controle

Het project is samengesteld in een Linux-omgeving zonder .NET SDK, Mono of Windows. Project-XML, solutionverwijzingen en ZIP-integriteit zijn gecontroleerd. Compileren en het gedrag van de Windows-shell konden hier niet worden getest.

Probeer eerst een tijdelijke testmap met onbelangrijke bestanden:

1. Maak `ProjectA/bin`, `ProjectA/obj`, `ProjectB/BIN`, `ProjectB/binary` en `ProjectA/bin/sub/obj` met een tekstbestand in elke map.
2. Zoek met beide opties aan. Verwacht drie kandidaten: `ProjectA/bin`, `ProjectA/obj` en `ProjectB/BIN`. De geneste obj-map komt niet apart in de lijst; `binary` ontbreekt.
3. Controleer dat de animatie zichtbaar blijft op een grotere mappenstructuur en dat de huidige map en aantallen veranderen.
4. Zet één kandidaat uit en verwerk de rest. Controleer dat de uitgevinkte kandidaat en `binary` blijven bestaan en dat verwijderde items in de Prullenbak staan.
5. Herstel de testitems via de Prullenbak.
6. Probeer alleen bin, alleen obj, annuleren tijdens zoeken, en een map waarvoor je geen toegang hebt.
7. Annuleer de bevestiging voor verwijderen en controleer dat alles blijft bestaan.

Bronbestanden: `Program.cs`, `MainForm.cs` (interface en voortgang) en `Cleaner.cs` (zoeken, controles en Prullenbak).


## Beveiliging van de actieve applicatie

De map van de draaiende BinObjOpruimer.exe en alle submappen worden overgeslagen.
Een bin- of obj-map die de actieve applicatie bevat, wordt evenmin aangeboden.
Vlak voor verwijderen wordt opnieuw gecontroleerd; ook een eerder geselecteerde
beveiligde map kan daardoor niet naar de prullenbak worden verplaatst.
Andere projecten onder dezelfde zoekmap blijven doorzoekbaar.
De beveiliging geldt voor de actieve programmalocatie, niet voor andere kopieën.
