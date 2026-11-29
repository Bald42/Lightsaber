# 7_SaberFeedback

Ветка: 7_SaberFeedback/develop. Создано 2026-11-28.

## Цель
Физический фидбек меча на телефоне — вибрация, вспышка (фонарик), в перспективе звук — без
сторонних плагинов, только встроенные возможности Unity/Android.

## Договорённости
1. Один канал хост → телефон (`SaberFeedbackNetwork`, `[TargetRpc]`) с enum `SaberFeedbackEvent
   {Deflected, Hit}` — вибрация/вспышка/звук различаются только на телефоне, сеть передаёт только
   «что случилось».
2. `ISaberFeedbackReceiver` (Lightsaber.Game) — абстракция получателя, чтобы Game не знал про
   Mirror. Реализация (`SaberFeedbackNetwork`) — в Lightsaber.Network.
3. `Deflected` стреляет в момент касания клинка снарядом (`DroneDuelManager.Deflect()`), а не при
   попадании отбитого снаряда по дрону (`DroneDamaged`) — то более позднее и не гарантированное
   событие (промах при отбитии — норм, см. 6_DroneDuel, граблю 5).
4. `Hit` = `DroneDuelManager.PlayerDamaged`.
5. Без контроля силы/яркости (нет её у `Handheld.Vibrate`/фонарика без стороннего плагина) —
   «сильнее» делаем как два импульса подряд вместо одного.
6. Чит-настройки фидбека (вибрация/вспышка/звук, вкл-выкл) — на телефоне (`FeedbackCheatTab`,
   только клиент, зеркально читам дуэли, которые только хост), через PlayerPrefs.
   TODO: переделать правильно на нормальные сейвы и настройки.

## Состав
1. `SaberFeedbackEvent`, `ISaberFeedbackReceiver` (Lightsaber.Game) — абстракция события и
   получателя.
2. `SaberFeedbackNetwork` (Lightsaber.Network) — `NetworkBehaviour`, сосед `SaberPlayerNetwork` на
   объекте игрока, `[TargetRpc]`.
3. `SaberFeedbackManager` (Lightsaber.Network) — слушает `DroneDuelManager.Deflected`/
   `PlayerDamaged`, шлёт фидбек на телефон через `ISaberFeedbackReceiver` из `SaberPlayerRegistry`.
4. `AndroidFlashlight` (Lightsaber.Network) — статический мост на Camera2 (`CameraManager.
   setTorchMode`) через `AndroidJavaObject`.
5. `SaberFeedbackPrefs` (Lightsaber.Network) — PlayerPrefs-флаги вкл/выкл для чита.
6. `FeedbackCheatTab` (Lightsaber.Cheats) — читы на телефоне.
7. `DroneDuelManager.Deflect()` + событие `Deflected` (Lightsaber.Game) — момент касания клинка
   снарядом, отдельно от `DamageDrone`/`DamagePlayer`.
8. `DroneCheatTab` (Lightsaber.Cheats, хост) — две новые настройки дуэли: «Отбитие всегда в бота»
   (`DroneSettings.AlwaysHitDroneOnDeflect`) и «Автоблок за игрока»
   (`DroneSettings.AutoDeflectPlayerHits`).
9. `NetworkRoleActivator` на объекте `Drone` в GameScene (`targetRole: Host`) — на телефоне дрон
   неактивен, не тратит ресурсы впустую (вся дуэль и так считается только на хосте).

## Читы
Хост, вкладка «Drone» (в дополнение к читам из 6_DroneDuel):
1. «Отбитие всегда в бота» — отбитый снаряд каждый кадр гонится за живой позицией дрона вместо
   разового прицеливания с разбросом, промах становится невозможен.
2. «Автоблок за игрока» — снаряд, долетевший до игрока без отбития, не наносит урон, а
   разворачивается на дрона, как будто игрок всё-таки отбил (тот же код, что и реальное отбитие).

Телефон, вкладка «Feedback» (см. Договорённости, п.6):
1. Вибрация, Вспышка, Звук — вкл/выкл, PlayerPrefs. «Звук» пока ни на что не влияет — звука ещё нет.

## Не делаем в этой фиче
Звук — отдельным чатом/веткой, тот же канал фидбека (`SaberFeedbackEvent`) уже готов его принять.

## Грабли
1. `Handheld.Vibrate()` не различает силу/длительность толчка. Имитируем через количество
   импульсов подряд (один слабый / два сильных), не через амплитуду.
2. Фонарик — Camera2 (`CameraManager.setTorchMode`), не открывает камеру и поэтому не конфликтует
   с остальной игрой. По докам Android 13+ разрешение камеры для этого вызова не нужно; на более
   старых версиях — не проверено на реальном устройстве.
3. `CameraCharacteristics.get(Key<T>)` — generic-метод, в class-файле его возвращаемый тип стёрт
   до `Object`. `AndroidJavaObject.Call<bool>("get", key)` ищет метод с сигнатурой, возвращающей
   примитив `Z` (bool) — такой сигнатуры в байткоде нет (там `Ljava/lang/Object;`), JNI не находит
   метод, кидает исключение. Лечится через `Call<AndroidJavaObject>("get", key)` (получить
   боксированный `Boolean`) и ручную распаковку `.Call<bool>("booleanValue")`. Грабля на будущее:
   то же самое ждёт любой другой generic-метод Java, вызванный через `AndroidJavaObject`.
4. Любое исключение внутри `AndroidFlashlight` просто выключает фонарик на сессию
   (`_isUnavailable = true`), игра не падает. Если на каком-то устройстве фонарик не включается —
   смотреть лог `[AndroidFlashlight]` (adb logcat или Development Build с подключённой консолью
   Unity), не гадать.
5. В редакторе (ParrelSync-клон) вибрация и фонарик не работают физически — `Handheld.Vibrate` и
   `AndroidJavaObject`-мост требуют реального Android-устройства, в коде стоит
   `#if UNITY_ANDROID && !UNITY_EDITOR`. Проверить фидбек можно только на телефоне.

## Грабли (чит «Отбитие всегда в бота»)
Снаряд гоняется за живой позицией дрона каждый кадр (перезаписывает цель полёта в `FixedUpdate`,
не разовое прицеливание). На тесте снаряды стабильно зависали в воздухе прямо у клинка, без
единого исключения в консоли. По логам (позиция снаряда не менялась ни на миллиметр кадр за
кадром, `Rigidbody.IsSleeping() == false`) нашли причину: `Projectile` писал `transform.rotation`
напрямую, хотя Rigidbody кинематический. У `SaberView` в этом же проекте поворот уже шёл через
`Rigidbody.MoveRotation()` именно по этой причине — не совпадение. В обычном полёте (цель
фиксирована, поворот почти не меняется кадр к кадру) это было незаметно; когда цель — живой
дёргающийся бот и поворот скачет резко каждый кадр, прямая запись `transform.rotation` сбивает
физике внутреннюю очередь на `MovePosition` того же тела, и тело физически перестаёт двигаться
(хотя `MovePosition` вызывается исправно). Фикс: `_rigidbody.MoveRotation(...)` вместо
`transform.rotation = ...`. Вывод на будущее: для любого кинематического Rigidbody — позиция и
поворот только через `MovePosition`/`MoveRotation`, никогда напрямую через `transform`, даже если
кажется, что для поворота это безобидно.

## Бэклог
Вибрация и фонарик с нормальным контролем силы/яркости — через нативный плагин (Android
`VibrationEffect` с амплитудой; `CameraManager.setTorchMode` с управлением яркостью на Android
13+). См. IDEAS.md.
