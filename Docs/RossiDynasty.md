# Rossi Dynasty | Little Italy

New York, 3. lipnja 1931. Do ponoći moraš kroz legalne blagajne oprati najmanje 550 dolara. Zadrži policijsku pažnju ispod 100 %. Partija se odvija u stvarnom vremenu. Počinje na pauzi kako bi mogao rasporediti ekipu.

## Prva partija

U Unityju otvori `Assets/_Project/Scenes/LittleItaly.unity` i pritisni Play. Za Windows pokreni `Builds/RossiDynasty/RossiDynasty.exe` uz ostatak njegove mape.

1. Klikni Enzov portret, zatim oznaku **Distillery** i **Operate** ili F. Ako ne vidiš oznake svih zgrada, odmakni kameru kotačićem.
2. Pošalji Vita u **Speakeasy** i Luciju u **Grocery**, oboje s naredbom **Operate**.
3. Odaberi Nica, **Speakeasy** i **Guard** ili G. Čuvar smanjuje rast policijske pažnje.
4. Pokreni vrijeme razmaknicom. Kamioni dostavljaju žito destileriji, piće baru i namirnice trgovini i restoranu. Posao staje ako ponestane robe ili operater ode.
5. Kad se u blagajni bara pojavi novac, odaberi Alda pa **Speakeasy** i **Collect** ili C. Nakon naplate Aldo ostaje čuvati ulaz. Ponovi naplatu kad u blagajni opet bude novca.
6. Svaka prodaja u trgovini ili restoranu omogućuje pranje dijela prljavog novca. U cilj se računa neto oprani iznos. Prihod same trgovine ostaje u njezinoj blagajni do naplate.
7. Tipkom L otvori knjige. Mito može prekinuti policijsku istragu. Nakon racije možeš platiti jamčevinu ili pričekati puštanje uhićenog člana.

## Upravljanje

| Kontrola | Radnja |
| --- | --- |
| Lijevi klik na portret ili osobu | Odabir člana ekipe |
| Shift i klik | Dodavanje člana u grupu |
| Lijevi klik na zgradu ili oznaku | Odabir objekta |
| Desni klik na ulicu | Pomicanje odabranih ljudi |
| WASD, Q i E, kotačić | Pomicanje, rotiranje i zumiranje kamere |
| Inspect / Center | Pogled pod krov ili centriranje kamere |
| F, G, C | Rad u objektu, straža i naplata |
| Razmaknica, 1, 2, 3, 4 | Pauza ili 1×, 2×, 4× i 8× |
| L ili Esc | Knjige, mito, jamčevina, nova partija i izlaz |

## Podešavanje u Inspectoru

U mapi `Assets/_Project/Data` otvori **Little Italy.asset** za iznos cilja, rok, trajanje ciklusa, ekipu, brzinu i kapacitet kamiona, postotak pranja i reakciju policije. Svaka zgrada ima svoj asset za zalihe, prihode, sastojke, proizvodnju i policijsku pažnju. Izmjene napravi izvan Play Modea. Nova partija čita katalog pri pokretanju.

Objekti se nalaze u `Assets/_Project/Prefabs`. Položaj ulaza dolazi iz objekta Entrance. Kod promjene broja članova ekipe ili primatelja dostava uskladi polja Models, Rings i Vehicles na objektu Rossi Dynasty. Postojeće rute koriste središnju ulicu. Za drugu mrežu ulica treba proširiti navigaciju.

## Opseg prototipa

Ovo je prvi igrivi blok, s jednom obitelji i sedam ekonomskih ili javnih funkcija uz sjedište. Policijska prijava i racija imaju vremenske faze. Svjedok i policijski automobil još nemaju zasebne fizičke likove. Bolnica označava lokaciju za buduću hitnu službu. Borbeni stavovi spremaju odabir, a taktička borba još nije spojena na njih.

Suparničke obitelji, širenje teritorija, nadogradnja sjedišta, razrađeno liječenje, spremanje partije i ostale četvrti iz plana još nisu uključeni. Modeli i portreti su izvorna privremena grafika. Zasebna eksperimentalna scena Breakwater s pucanjem, vožnjom i morem ne dijeli stanje s ovom partijom. Izravno upravljanje Capom ostaje za kasniju fazu.
