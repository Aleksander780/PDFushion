# PDFushion

Бесплатный кроссплатформенный инструмент для работы с PDF: просмотр, защита паролем, сжатие, разбиение, объединение и печать.

[![License](https://img.shields.io/badge/license-Free%20Non--Commercial-blue)](#лицензия)
[![Platform](https://img.shields.io/badge/platform-Windows%20%7C%20Linux-lightgrey)](#системные-требования)
[![.NET](https://img.shields.io/badge/.NET-8.0-purple)](https://dotnet.microsoft.com/)

---

## Содержание

- [О программе](#о-программе)
- [Возможности](#возможности)
- [Скриншоты](#скриншоты)
- [Системные требования](#системные-требования)
- [Установка и запуск](#установка-и-запуск)
- [Использование](#использование)
- [Архитектура](#архитектура)
- [Технологии и библиотеки](#технологии-и-библиотеки)
- [Структура проекта](#структура-проекта)
- [Развитие проекта](#развитие-проекта)
- [Лицензия](#лицензия)
- [Контакты](#контакты)

---

## О программе

**PDFushion** — это бесплатное и удобное приложение для работы с PDF-файлами, написанное на **Avalonia UI** (.NET). Программа объединяет в себе просмотрщик PDF и набор утилит для обработки документов: шифрование, сжатие, разбиение, объединение и печать.

Проект разработан как **кроссплатформенное** решение с полноценной поддержкой **Windows** и **Linux**. Все ключевые операции (рендер, печать, ассоциация файлов) реализованы через **платформенные стратегии**, что обеспечивает нативное поведение на каждой ОС.

Программа распространяется **бесплатно** и не может использоваться в коммерческих целях.

---

## Возможности

### Просмотр PDF
- Постраничная навигация с миниатюрами страниц
- Масштабирование (10%–500%)
- Поворот страниц (90°, 180°, 270°) с пересчётом координат ссылок
- Отображение внутренних и внешних ссылок
- Извлечение текста со страницы (с разбивкой на слова и строки)
- Открытие из командной строки и через Drag & Drop
- Ленивая подгрузка миниатюр (фоновая очередь рендера)

### Защита паролем
- Шифрование PDF с использованием **AES-256**
- Открытие зашифрованных PDF с запросом пароля
- Расшифровка во временный файл с автоматической очисткой
- Проверка корректности пароля до расшифровки

### Сжатие
- Адаптивный подбор DPI (72–300) и JPEG-качества (30–90)
- До **5 попыток** сжатия с постепенным уменьшением параметров
- Оценка итогового размера до начала сжатия (пробный рендер 1–3 сканов)
- Конвертация в градации серого
- Текстовые страницы копируются без потерь, сканы пережимаются в JPEG
- Автоматическое удаление результата, если он больше оригинала

### Разбиение
- Разбивка PDF на отдельные страницы в выбранную папку
- Прогресс по страницам
- Автоматическая очистка предыдущего результата

### Объединение
- Добавление нескольких PDF-файлов
- Предпросмотр страниц с миниатюрами
- Удаление и перестановка страниц
- Выбор пути сохранения

### Печать
- Выбор принтера (список + принтер по умолчанию)
- Диапазон: все страницы или одна страница
- Дуплексная печать (двусторонняя)
- Количество копий (1–99)
- Прогресс печати
- **Windows:** через `PdfiumViewer` + GDI (STA-поток)
- **Linux:** через CUPS (`lp` / `lpstat`)

### Настройки
- Назначение PDFushion приложением по умолчанию для `.pdf`
- **Windows:** реестр + `SHOpenWithDialog` + `SHChangeNotify`
- **Linux:** `.desktop`-файл + `xdg-mime`
- Проверка текущего статуса

### О программе
- Версия, описание, лицензия
- Список используемых библиотек
- Ссылки на обновления и исходный код

---

## Скриншоты

*Добавьте сюда скриншоты главного окна, диалога пароля, сжатия, объединения и печати.*

---

## Системные требования

| Параметр | Значение |
|---|---|
| **ОС** | Windows 10/11, Linux (x64) |
| **Платформа** | .NET 8.0 |
| **Память** | Минимум 512 МБ (рекомендуется 2 ГБ) ОЗУ |
| **Диск** | ~150 МБ |
| **Доп. ПО (Linux)** | `cups` (`lp`, `lpstat`), `xdg-utils` (`xdg-mime`), `update-desktop-database` |

---

## Установка и запуск

### Сборка из исходников

```bash
# Клонировать репозиторий
git clone https://github.com/Aleksander780/PDFushion.git
cd PDFushion

# Восстановить зависимости
dotnet restore

# Собрать
dotnet build -c Release

# Запустить
dotnet run --project PDF_reader
```

### Публикация

```bash
# Windows (self-contained)
dotnet publish PDF_reader -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true

# Linux (self-contained)
dotnet publish PDF_reader -c Release -r linux-x64 --self-contained true -p:PublishSingleFile=true
```

### Запуск из командной строки

```bash
PDFushion.exe "path/to/document.pdf"
```

---

## Использование

### Открытие PDF
1. Нажмите **«Открыть»** или перетащите файл в окно.
2. Если PDF зашифрован — появится диалог ввода пароля.
3. Используйте **стрелки** или **миниатюры** для навигации.

### Защита паролем
1. Откройте PDF.
2. Нажмите **«Установить пароль»**.
3. Введите пароль и подтверждение.
4. Выберите путь сохранения.
5. Готово — файл зашифрован (AES-256).

### Сжатие
1. Откройте PDF.
2. Нажмите **«Сжать»**.
3. Настройте **качество** (0–100) и **градации серого**.
4. Ознакомьтесь с **оценкой размера**.
5. Нажмите **«Сжать»** — программа подберёт оптимальные DPI/JPEG.

### Разбиение
1. Откройте PDF.
2. Нажмите **«Разбить»**.
3. Выберите папку для сохранения.
4. Нажмите **«Разбить»** — каждая страница станет отдельным PDF.

### Объединение
1. Нажмите **«Объединить»**.
2. Добавьте PDF-файлы (текущий добавляется автоматически).
3. Нажмите **«Подготовить»** — отобразятся страницы.
4. Удалите/переставьте страницы при необходимости.
5. Нажмите **«Объединить»** и выберите путь сохранения.

### Печать
1. Откройте PDF.
2. Нажмите **«Печать»**.
3. Выберите принтер, диапазон, дуплекс, копии.
4. Нажмите **«Печать»**.

---

## Архитектура

### Слои

```
┌─────────────────────────────────────────────────────────────┐
│  Views (Avalonia XAML)                                       │
│  MainWindow, SetPasswordView, PasswordDialogView, ...       │
│  — XAML + code-behind (Drag&Drop, ссылки)                   │
└──────────────────────────┬──────────────────────────────────┘
                           │ Binding (DataContext)
┌──────────────────────────▼──────────────────────────────────┐
│  ViewModels (CommunityToolkit.Mvvm)                         │
│  MainViewModel, PrintViewModel, CompressViewModel,          │
│  SplitFileViewModel, MergeViewModel, SettingsViewModel,     │
│  AboutViewModel, SetPasswordViewModel,                      │
│  PasswordDialogViewModel, PageThumbnailViewModel,           │
│  MergePageViewModel                                         │
│  — ObservableObject, [ObservableProperty], [RelayCommand]   │
│  — оркестрация, без PDF-логики                              │
└──────────────────────────┬──────────────────────────────────┘
                           │ ServiceLocatorSingleton.GetService<T>()
┌──────────────────────────▼──────────────────────────────────┐
│  Services (бизнес-логика)                                    │
│                                                              │
│  ┌─ PDF-операции ──────────────────────────────────────┐    │
│  │ PdfRenderService   (рендер, ссылки, размеры)        │    │
│  │ PdfCompressService (сжатие, оценка)                 │    │
│  │ PdfSplitService    (разбивка)                       │    │
│  │ PdfEncryptService  (шифрование AES-256)             │    │
│  │ PdfPasswordService (проверка, расшифровка)          │    │
│  │ WordListenerService + WordListener (извлечение)     │    │
│  └─────────────────────────────────────────────────────┘    │
│                                                              │
│  ┌─ Платформенные стратегии ───────────────────────────┐    │
│  │ IPrintStrategy → WindowsPrintStrategy /             │    │
│  │                  UnixPrintStrategy                  │    │
│  │ IPdfAssociationStrategy → WindowsPdfAssociation...  │    │
│  │                           LinuxPdfAssociation...    │    │
│  └─────────────────────────────────────────────────────┘    │
│                                                              │
│  ┌─ Инфраструктура ────────────────────────────────────┐    │
│  │ SettingsService      (JSON-конфиг)                  │    │
│  │ LoadingFileService   (диалог открытия + warmup)     │    │
│  │ SetPasswordDialogService (диалог нового пароля)     │    │
│  │ PasswordDialogService    (диалог ввода пароля)      │    │
│  │ LifecycleManager     (управление ILifeCycle)        │    │
│  └─────────────────────────────────────────────────────┘    │
└──────────────────────────┬──────────────────────────────────┘
                           │
┌──────────────────────────▼──────────────────────────────────┐
│  Model (DTO / value objects)                                 │
│  PdfDocumentModel, PdfLinkModel, PdfPageTextModel,          │
│  PdfTextLine, PdfTextWord, PdfPageKind,                     │
│  PrintSettings, PrintRangeMode, DuplexMode,                 │
│  CompressProgress, SplitProgress,                           │
│  LinkItem, LibraryGroup, AppSettings                        │
└─────────────────────────────────────────────────────────────┘

┌─────────────────────────────────────────────────────────────┐
│  Infrastructure / Cross-cutting                              │
│  ServiceLocatorSingleton, ServiceFactory,                    │
│  PagesNavigatorSingleton,                                    │
│  Converters (BoolToFontStyle, BoolToFontWeight),            │
│  Interfaces (IService<T>, ILifeCycle, IPrintStrategy,       │
│              IPdfAssociationStrategy)                        │
└─────────────────────────────────────────────────────────────┘
```

### Ключевые паттерны

| Паттерн | Где используется |
|---|---|
| **MVVM** | Views ↔ ViewModels ↔ Services |
| **Service Locator** | `ServiceLocatorSingleton` + `ServiceFactory` |
| **Factory** | `ServiceFactory.Create<T>()` |
| **Lifecycle** | `ILifeCycle` + `LifecycleManager` |
| **Strategy** | `IPrintStrategy`, `IPdfAssociationStrategy` |
| **Command** | `[RelayCommand]` в каждом VM |
| **Observer** | `ObservableObject`, `Finished` event |
| **Facade** | `PdfPrintService`, `WordListenerService`, `PdfPasswordService` |
| **Adapter** | `WordListener` (iText7 → model) |
| **Null Object** | `PdfPageTextModel.Empty()` |
| **Immutable / Value Object** | `record`s, get-only DTO |
| **Lazy Initialization** | `Lazy<Task>` warmup PDFium |
| **Cancellation** | `CancellationTokenSource` в `PdfRenderService` |
| **Navigation Stack** | `PagesNavigatorSingleton` |

### Жизненный цикл сервисов

```
ServiceFactory.GetService<T>()
    │
    ├─ если есть в кэше → вернуть
    │
    └─ создать через Activator.CreateInstance<T>()
            │
            ├─ если ILifeCycle → LifecycleManager.Register()
            │       │
            │       └─ StartLifeCycle()
            │
            └─ вернуть экземпляр
```

При выходе:
```
ServiceFactory.DisposeAll()
    │
    └─ LifecycleManager.DisposeAll()
            │
            └─ для каждого ILifeCycle в обратном порядке → Dispose()
```

---

## Технологии и библиотеки

### Основные

| Библиотека | Назначение |
|---|---|
| **Avalonia UI** | Кроссплатформенный UI-фреймворк |
| **iText7** | Работа с PDF: пароли, слияние, разбиение, извлечение текста |
| **PDFtoImage** | Рендер PDF-страниц в изображения (PDFium) |
| **PdfiumViewer.Updated** | Печать PDF на Windows (через PDFium) |
| **SkiaSharp** | Поворот и обработка растровых изображений |
| **Docnet.Core** | Быстрое чтение PDF |

### Инфраструктура и UI

| Библиотека | Назначение |
|---|---|
| **CommunityToolkit.Mvvm** | MVVM-паттерны и команды (`[ObservableProperty]`, `[RelayCommand]`) |
| **MsBox.Avalonia** | Диалоговые окна сообщений |
| **Avalonia.Themes.Fluent** | Тема оформления |
| **Avalonia.Fonts.Inter** | Шрифт по умолчанию |

### Платформенные API

| API | Назначение |
|---|---|
| **Windows Registry** (`Microsoft.Win32.Registry`) | Ассоциация файлов, определение принтеров |
| **WMI** (`System.Management`) | Fallback для списка принтеров |
| **`shell32.dll`** (`SHOpenWithDialog`, `SHChangeNotify`) | Диалог «Открыть с помощью», уведомление оболочки |
| **`kernel32.dll`** (`RtlMoveMemory`) | Копирование пикселей (Windows) |
| **`libc`** (`memcpy`) | Копирование пикселей (Linux) |
| **CUPS** (`lp`, `lpstat`) | Печать на Linux |
| **`xdg-mime`**, **`update-desktop-database`** | Ассоциация файлов на Linux |

### Использование ключевых библиотек

#### iText7

```csharp
// Шифрование AES-256
var writerProps = new WriterProperties()
    .SetPdfVersion(PdfVersion.PDF_2_0)
    .SetStandardEncryption(
        Encoding.UTF8.GetBytes(password),
        Encoding.UTF8.GetBytes(password),
        EncryptionConstants.ALLOW_PRINTING | EncryptionConstants.ALLOW_COPY,
        EncryptionConstants.ENCRYPTION_AES_256);

using var writer = new PdfWriter(targetPath, writerProps);
using var doc = new PdfDocument(reader, writer);
```

```csharp
// Слияние страниц
using var targetDoc = new PdfDocument(new PdfWriter(targetPath));
using var sourceDoc = new PdfDocument(new PdfReader(sourcePath));
sourceDoc.CopyPagesTo(pageNumber, pageNumber, targetDoc);
```

```csharp
// Извлечение текста с кастомным listener
var listener = new WordListener();
PdfTextExtractor.GetTextFromPage(page, listener);
```

#### PDFtoImage

```csharp
using var stream = File.OpenRead(filePath);
using var skBitmap = Conversion.ToImage(
    stream,
    page: pageIndex,
    options: new RenderOptions(Dpi: 150));
```

#### SkiaSharp

```csharp
// Поворот на 90°
var rotated = new SKBitmap(newH, newW, source.ColorType, source.AlphaType);
using var canvas = new SKCanvas(rotated);
canvas.Translate(newW, 0);
canvas.RotateDegrees(90);
canvas.DrawBitmap(source, 0, 0);
```

#### CommunityToolkit.Mvvm

```csharp
public partial class CompressViewModel : ViewModelBase
{
    [ObservableProperty] private int _quality = 100;

    [RelayCommand(CanExecute = nameof(CanStart))]
    private async Task StartCompression() { ... }

    partial void OnQualityChanged(int value) { ... }
}
```

## Развитие проекта

### Что можно добавить

#### Ближний горизонт
- **Unit-тесты** на чистые функции: `WordListener`, `MapQualityToDpi`, `PrintSettings.Normalize`, `PdfRenderService.RotateRect`
- **Логирование** (Serilog → файл + Debug) вместо `Debug.WriteLine` и `MessageBox`
- **`IDialogService`** — вынести `MessageBox` из моделей и сервисов
- **Потокобезопасность** `ServiceLocatorSingleton.Instance` (`Lazy<T>`)
- **Разбить `MainViewModel`** на сервисы: `DocumentService`, `NavigationService`, `PasswordService`
- **CI/CD** (GitHub Actions: build + test + release)

#### Средний горизонт
- **Поиск по тексту** с подсветкой (на базе `WordListenerService`)
- **Выделение и копирование текста** (сейчас только `CurrentPagePlainText`)
- **Аннотации** (highlight, sticky notes) через iText7
- **Закладки / оглавление** (PDF outline → дерево в UI)
- **Экспорт страниц в PNG/JPG**
- **Печать диапазона** (`From–To`), а не только «все/одна»
- **`TwoSidedShortEdge`** для дуплекса
- **Недавние файлы** (MRU-список)
- **Тёмная тема** (Fluent уже подключена)
- **Локализация** (RU/EN)

#### Дальний горизонт
- **Табы** (несколько PDF одновременно) — потребует рефакторинга `MainViewModel` и навигации
- **Сравнение двух PDF** (diff страниц)
- **OCR** для сканов (Tesseract)
- **Конвертация PDF → DOCX/HTML**
- **Плагины / расширения**

### Как добавить новый сервис

1. Создайте класс в `Services/`, реализующий `ILifeCycle` (если нужен lifecycle):

```csharp
public class MyService : ILifeCycle
{
    public void StartLifeCycle() { /* инициализация */ }
    public Task ExecutingLifeCycleAsync() => Task.CompletedTask;
    public void Dispose() { /* освобождение */ }
}
```

2. Используйте в ViewModel:

```csharp
var service = ServiceLocatorSingleton.Instance.GetService<MyService>();
```

**Всё.** Контейнер создаст сервис лениво, зарегистрирует lifecycle и вызовет `StartLifeCycle()`.

### Как добавить новую платформенную стратегию

1. Создайте интерфейс (как пример: `IPrintStrategy`):

```csharp
public interface IMyStrategy
{
    Task<string> DoSomethingAsync();
}
```

2. Реализуйте для Windows и Linux:

```csharp
public class WindowsMyStrategy : IMyStrategy { ... }
public class LinuxMyStrategy : IMyStrategy { ... }
```

3. Выбор в фасаде:

```csharp
public class MyService
{
    private readonly IMyStrategy _strategy = OperatingSystem.IsWindows()
        ? new WindowsMyStrategy()
        : new LinuxMyStrategy();
}
```

### Как добавить новую страницу (VM)

1. Создайте `MyViewModel : ViewModelBase`.
2. Создайте `MyView.axaml`.
3. Навигация:

```csharp
PagesNavigatorSingleton.Instance.NavigateTo(new MyViewModel());
```

---

## Лицензия

Программа распространяется **бесплатно** и **не может использоваться в коммерческих целях**.

```
Copyright (c) 2026 BitSaber

This software is provided "as is", without warranty of any kind.
Free for non-commercial use.
```
