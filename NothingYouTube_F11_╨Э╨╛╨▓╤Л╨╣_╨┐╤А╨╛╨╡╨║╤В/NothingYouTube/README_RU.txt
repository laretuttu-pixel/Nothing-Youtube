NOTHING YOUTUBE — Windows 11

Это отдельное настольное приложение с собственным окном и интерфейсом в стиле Nothing OS.
Это НЕ расширение и НЕ мод для Edge/Firefox/Яндекс Браузера.
YouTube отображается внутри приложения через Microsoft WebView2.

СБОРКА EXE НА WINDOWS 11
1. Установи .NET 8 SDK с официального сайта Microsoft: https://dotnet.microsoft.com/download/dotnet/8.0
2. Распакуй архив в отдельную папку.
3. Открой PowerShell в этой папке.
4. Выполни: dotnet publish -c Release
5. Готовый NothingYouTube.exe появится в папке:
   bin\Release\net8.0-windows\win-x64\publish\

При первой сборке нужен интернет для загрузки пакета WebView2.
Для работы приложения нужен Microsoft Edge WebView2 Runtime (на большинстве Windows 11 он уже установлен).

ВАЖНО ПРО ВХОД В АККАУНТ
YouTube может ограничивать вход Google в некоторых встроенных браузерных компонентах.
Если авторизация не сработает, это ограничение Google/YouTube, а не пароль или ошибка приложения.
Не вводи пароль Google на сторонних страницах и не отключай защиту аккаунта.
