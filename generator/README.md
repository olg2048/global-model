# Генератор ЦК201

Конфигурация, шаблоны и внешний раннер, который работает **без Excel**.

## Состав

| Путь | Что это |
|---|---|
| `data/GNRC.xlsx` | конфигурация, один лист `GNRC`, без макросов |
| `templates/*.txt` | 26 шаблонов |
| `runner/Generator.cs` | внешний раннер на C# |
| `runner/build.cmd` | сборка `ck201-gen.exe` |
| `runner/run.cmd` | запуск с путями по умолчанию |
| `tests/golden.txt` | эталон: 1363 строки, MD5 `f3cdaa…` |
| `graph/`, `viewer/` | FB-диаграмма `GNRC` |
| `editor/` | локальный редактор связей с записью в книгу |

## Сборка

Из корня проекта:

```bat
generator\runner\build.cmd
```

Требуется только .NET Framework 4.x (есть в Windows). Excel не нужен.

## Запуск

```bat
generator\runner\run.cmd
```

Или с явными путями:

```bat
generator\runner\ck201-gen.exe --gnrc generator\data\GNRC.xlsx --templates generator\templates --out out\Программа С для АСУСИМ.txt
```

Параметры:

| Параметр | По умолчанию |
|---|---|
| `--gnrc` | `generator\data\GNRC.xlsx` |
| `--templates` | `generator\templates` |
| `--out` | `out\Программа С для АСУСИМ.txt` |

Вход — только `.xlsx` с листом `GNRC`.

## Результат

При успехе раннер **ничего не печатает** и возвращает код 0. Ошибки — в stderr, код 1; неверные пути — код 2.

Проверено: файл **побайтово совпадает** с эталоном `tests/golden.txt` — 1363 строки, MD5 `f3cdaacbca640682b0d1560a9f74bfc6`.

## Тесты

```bat
generator\tests\run-tests.cmd
```

Уровни: `--unit` (46), `--integration` (12), `--e2e` (6 сценариев, 15 проверок). Подробно — `docs/14_ТЕСТЫ.md`.

## Просмотрщик FB-диаграммы

```bat
generator\graph\build-graph.cmd
start generator\viewer\index.html
```

Собирает `graph.js`/`graph.json` из `GNRC.xlsx` и `ports.json`. Подробно — `generator/viewer/README.md`.

Правка связей с записью в книгу:

```bat
generator\editor\serve.cmd
```

Подробно — `generator/editor/README.md`.

## Как обновлять конфигурацию

1. Открыть `data/GNRC.xlsx` в Excel или запустить `editor\serve.cmd` и править связи в браузере.
2. Изменить лист `GNRC` (колонка D — входы).
3. Сохранить и запустить `run.cmd`.

Excel нужен только для редактирования; при генерации он не открывается.

## Отличия от прежней версии

- Нет Excel: пути задаются параметрами.
- Нет `MsgBox` и финального сообщения: успех — тишина и код 0.
- Ошибки не глотаются: печатаются в stderr и дают код 1.
- Логика подстановки проверена побайтовым сравнением с эталоном.
