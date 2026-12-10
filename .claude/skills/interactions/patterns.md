# Vzory interakce

Každé ťuknutí si zaslouží odpověď. Vzor použij jen tam, kde aplikaci zlepší. API uvedená níže ověř v dokumentaci verze, kterou projekt používá; experimentální jsou tak označená.

Společné hodnoty: krátké přechody 150 až 250 ms, větší pohyb a pružiny do 400 ms, potvrzení úspěchu zobraz 1 až 1,5 s. Spinner ukaž až po zhruba 150 ms, ať při rychlé odpovědi nebliká.

## 1. Spinner, pak fajfka
- **Kde:** každé tlačítko, které volá server (uložit, odeslat, zaplatit, koupit).
- **Chování:** `idle → loading → success → idle` (nebo přechod dál), při chybě `error` s hláškou a návratem do `idle`. Během `loading` zablokované, pevná šířka. Na serveru idempotentní klíč, ať opakování nezaplatí dvakrát.
- **Čtečka:** `aria-busy="true"` a text „Načítání“, úspěch oznámit přes `aria-live="polite"` („Uloženo“).
- **Web:** stav v komponentě, ikona přes prolnutí; Motion `AnimatePresence` (import z `motion/react`, dřív balíček `framer-motion`) pro výměnu obsahu.
- **SwiftUI:** `ProgressView()` a `Image(systemName: "checkmark")` s `.contentTransition(.symbolEffect(.replace))`, `.disabled(isLoading)`, `.sensoryFeedback(.success, trigger: done)`.
- **React Native:** `ActivityIndicator`, výměna přes Reanimated `FadeIn`/`FadeOut`. Oznámení na iOS `AccessibilityInfo.announceForAccessibility("Uloženo")`; Android 16 tato oznámení označil za zastaralá, proto stavový text s `accessibilityLiveRegion="polite"`.
- **Flutter:** `AnimatedSwitcher` mezi `CircularProgressIndicator` a `Icon(Icons.check)`, `onPressed: null` během načítání, stavový text v `Semantics(liveRegion: true)`. `SemanticsService` oznámení jen tam, kde `MediaQuery.supportsAnnounce` vrací true.

## 2. Podržet pro potvrzení
- **Kde:** velké a riskantní akce (zaplatit, poslat peníze, smazat účet). Ne u častých akcí.
- **Chování:** tlačítko se plní po dobu 1 až 1,5 s, po puštění dřív se výplň vrátí a nic se nestane. Po dokončení haptika a pak vzor 1.
- **Čtečka a klávesnice:** podržení nejde provést; nabídni dvojité potvrzení nebo vlastní akci („Potvrdit platbu“).
- **Web:** `pointerdown` spustí animaci, `pointerup`, `pointerleave` a `pointercancel` ji zruší; dokončení přes `transitionend` nebo časovač. Klávesnice: podržení Enter nebo mezerníku.
- **SwiftUI:** `onLongPressGesture(minimumDuration:perform:onPressingChanged:)` a výplň animovaná podle stavu stisku.
- **React Native:** Gesture Handler `Gesture.LongPress().minDuration(1200)` a výplň přes `withTiming` ve sdílené hodnotě; `accessibilityActions` pro čtečku.
- **Flutter:** `GestureDetector` s `onLongPressStart`/`onLongPressEnd` a `AnimationController`.

## 3. Posunout pro potvrzení
- **Kde:** rezervace, objednávky a cokoli, co se nesmí stát omylem (v kapse).
- **Chování:** úchyt se táhne přes celou dráhu; před koncem se po puštění pružinou vrátí. Na konci haptika a vzor 1.
- **Čtečka a klávesnice:** běžné tlačítko nebo vlastní akce místo tažení.
- **Web:** pointer events s `setPointerCapture`, posun přes `transform`, klávesnice šipkami nebo Enter.
- **SwiftUI:** `DragGesture` s ořezáním posunu na šířku dráhy, návrat `.spring`.
- **React Native:** `Gesture.Pan()`, `withSpring` zpět, potvrzení do JS přes `scheduleOnRN` z `react-native-worklets` (Reanimated 4, `runOnJS` je tam zastaralé) nebo `runOnJS` (Reanimated 3).
- **Flutter:** vlastní widget s `GestureDetector.onHorizontalDragUpdate` a `onHorizontalDragEnd`.

## 4. Zatřesení při chybě
- **Kde:** špatný kód, heslo, neplatné pole.
- **Chování:** 3 až 4 kmity vodorovně do 8 px, celkem kolem 300 ms, chybová haptika, pod polem text chyby. Při omezeném pohybu jen červený rámeček a text.
- **Čtečka:** chybový text propojený s polem (`aria-describedby`, `aria-invalid`) a oznámený.
- **Web:** `@keyframes` s `translateX`, třídu přidat a po `animationend` odebrat.
- **SwiftUI:** `.keyframeAnimator` nebo `GeometryEffect` se sinusovým posunem, `.sensoryFeedback(.error, trigger:)`.
- **React Native:** `withSequence(withTiming(-8), withRepeat(withTiming(8), 3, true), withTiming(0))`.
- **Flutter:** `AnimationController` s `TweenSequence` nebo `Transform.translate` podle sinu.

## 5. Srdíčko s odrazem
- **Kde:** lajky, oblíbené, uložit.
- **Chování:** zmenšení na 0,8 a odraz pružinou přes 1,2 zpět na 1, malý výbuch částic jen při zapnutí. Stav se ukáže hned (optimisticky), při chybě se vrátí.
- **Čtečka:** přepínač s `aria-pressed` nebo `accessibilityState={{ selected }}`.
- **SwiftUI:** `.symbolEffect(.bounce, value: isLiked)`, `.contentTransition(.symbolEffect(.replace))`.
- **Web, RN, Flutter:** scale pružinou (Motion `whileTap`, Reanimated `withSpring`, Flutter `ScaleTransition` s `Curves.elasticOut`).

## 6. Přechod do detailu
- **Kde:** karty a tlačítka, která otevírají detail. Uživatel vidí, odkud přišel.
- **Chování:** prvek se zvětší do nové obrazovky, zpět se zmenší na své místo. Při omezeném pohybu prolnutí.
- **Web:** View Transitions API (`document.startViewTransition`, `view-transition-name`), v Reactu Motion `layoutId`.
- **SwiftUI (iOS 18+):** `.matchedTransitionSource(id:in:)` na zdroji a `.navigationTransition(.zoom(sourceID:in:))` na cíli.
- **React Native:** Reanimated shared element transitions (stejný `sharedTransitionTag` na obou obrazovkách). Od Reanimated 4.8 zapnuté ve výchozím stavu, ve 4.2 až 4.7 za příznakem `ENABLE_SHARED_ELEMENT_TRANSITIONS`, ve 3.x experimentální. Ověř podporu ve verzi navigace.
- **Flutter:** `Hero` se stejným `tag`.

## 7. „Zkopírováno“
- **Kde:** každé kopírování do schránky (kódy, odkazy, referral kódy).
- **Chování:** text a ikona se na 1,5 s změní na „Zkopírováno“ s fajfkou, pak zpět. Lehká haptika.
- **Čtečka:** oznámit „Zkopírováno“.
- **Web:** `navigator.clipboard.writeText` (jen v zabezpečeném kontextu), chybu ošetřit.
- **SwiftUI:** `UIPasteboard.general.string`. **Expo:** `expo-clipboard` `setStringAsync`. **Flutter:** `Clipboard.setData`.

## 8. Důvod zablokování
- **Kde:** každé zablokované tlačítko.
- **Chování:** pod tlačítkem nebo v něm text s chybějícím krokem („Přidej kartu a pokračuj“). Ťuknutí na zablokované tlačítko může ukázat, co chybí, nebo posunout na pole.
- **Čtečka:** na webu `aria-disabled="true"` místo `disabled` (zůstane zaměřitelné) a důvod přes `aria-describedby`; v RN `accessibilityHint`; v SwiftUI `.accessibilityHint`.

## 9. Plus menu
- **Kde:** hlavní tlačítko „vytvořit“ s několika možnostmi. U jedné možnosti nepatří.
- **Chování:** plus se otočí o 45° na křížek, položky vyjedou postupně (stagger 30 až 50 ms). Zavře se ťuknutím mimo nebo klávesou Escape.
- **Čtečka:** `aria-expanded`, `aria-haspopup="menu"`, fokus do menu a zpět na tlačítko.
- **SwiftUI:** `Menu` nebo vlastní stav s `.rotationEffect`. **RN:** Reanimated `withSpring` a `entering` s `delay`. **Flutter:** `AnimatedRotation` a `AnimatedSlide`.

## 10. Pružný přepínač
- **Kde:** přepínače v nastavení.
- **Chování:** jezdec pružinou s malým přestřelem, barva přechodem, haptika výběru. Změna se uloží hned, při chybě se vrátí s hláškou.
- **Čtečka:** `role="switch"` a `aria-checked`, v RN `accessibilityRole="switch"`.
- **SwiftUI:** systémový `Toggle` (už pruží) a `.sensoryFeedback(.selection, trigger:)`. **Flutter:** `Switch.adaptive` a `HapticFeedback.selectionClick`.

## 11. Liquid glass
- **Kde:** plovoucí tlačítka nad fotkami nebo mapou. Nad plochou barvou nemá smysl.
- **SwiftUI (iOS 26+):** `.glassEffect()` nebo `.buttonStyle(.glass)`; na starším iOS `.background(.ultraThinMaterial)`.
- **Web:** `backdrop-filter: blur(...) saturate(...)` s průhledným pozadím a jemným okrajem, fallback přes `@supports`.
- **Expo:** `expo-blur` `BlurView`. **Flutter:** `BackdropFilter` s `ImageFilter.blur`.
- Kontrast textu ověř nad nejsvětlejším i nejtmavším pozadím.

## 12. Zpět místo „Opravdu?“
- **Kde:** mazání a archivace, které jdou vrátit. Ne u nevratných akcí (platba, odeslání e-mailu jiným lidem): tam vzor 2 nebo 3.
- **Chování:** položka zmizí hned, toast „Smazáno · Zpět“ 5 s. Skutečné smazání až po vypršení, nebo měkké smazání na serveru s obnovou.
- **Čtečka:** toast v `aria-live`, akce Zpět dosažitelná klávesnicí a s dostatkem času.
- **Flutter:** `SnackBar` s `SnackBarAction`.

## 13. Skutečný průběh
- **Kde:** nahrávání, export a cokoli nad 2 s.
- **Chování:** tlačítko nebo pruh se plní skutečným procentem. Když průběh není známý, neurčitý ukazatel; procenta si nevymýšlej. Možnost zrušit.
- **Čtečka:** `role="progressbar"` s `aria-valuenow`, oznamovat po větších krocích.
- **Web:** `XMLHttpRequest.upload.onprogress` (u `fetch` průběh nahrávání obecně není). **Expo:** do SDK 54 `createUploadTask` z `expo-file-system/legacy` s callbackem průběhu; novější SDK mají v `expo-file-system` třídu `File` s nahráváním a `onProgress` (ověř ve verzi projektu). **Flutter:** `onSendProgress` v Dio.

## 14. Haptika
- **Kde:** mobil: úspěch, chyba a důležité dotyky. Ne na každý dotyk.
- **Chování:** úspěch a chyba mají odlišný vzor, výběr (přepínač, posuvník) lehké cvaknutí.
- **SwiftUI:** `.sensoryFeedback(.success | .error | .selection | .impact, trigger:)`, starší iOS `UINotificationFeedbackGenerator`.
- **Expo:** `Haptics.notificationAsync(Haptics.NotificationFeedbackType.Success)`, `Haptics.selectionAsync()`, `Haptics.impactAsync(Haptics.ImpactFeedbackStyle.Light)`; na Androidu dej přednost `performAndroidHapticsAsync`. V úsporném režimu iOS haptika nehraje, stav proto nesmí záviset jen na ní.
- **Flutter:** `HapticFeedback.lightImpact()`, `mediumImpact()`, `selectionClick()`.
- **Web:** `navigator.vibrate` jen na Androidu; na webu haptiku vynech.

## Omezený pohyb
- **Web:** `@media (prefers-reduced-motion: reduce)`, Motion `useReducedMotion()`.
- **SwiftUI:** `@Environment(\.accessibilityReduceMotion)`.
- **React Native:** Reanimated `useReducedMotion()` nebo `AccessibilityInfo.isReduceMotionEnabled()`.
- **Flutter:** `MediaQuery.disableAnimationsOf(context)`.