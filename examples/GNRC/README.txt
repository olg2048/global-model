Пример «Полная модель GNRC»
==========================

Бывшая стартовая книга generator\data\GNRC.xlsx: полная глобальная модель
ЦК201 — 442 блока, 658 связей, 1362 строки вывода.

СОСТАВ
- GNRC.xlsx — проект (лист GNRC).
- golden.txt — эталонный вывод полной модели (1362 строки, cp1251).

КАК ОТКРЫТЬ
1. Запустите Gnrc Studio.
2. «Проекты…» (Ctrl+Shift+O).
3. Если проекта нет в списке, скопируйте GNRC.xlsx в папку progects
   и откройте список снова.
4. Выберите GNRC.xlsx.

ГЕНЕРАЦИЯ
model-gen.exe --gnrc examples\GNRC\GNRC.xlsx --templates templates --out out\GNRC-full.txt

Стартовый проект generator\data\GNRC.xlsx — учебный «Стендер» (116 строк).
