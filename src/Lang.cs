// Interface languages. English texts in the code are the keys; this file holds the translations.
// To add a language: add its code and name below, and a dictionary like Ukrainian.
using System;
using System.Collections.Generic;

namespace TallyPane
{
    static class Lang
    {
        public static readonly string[] Codes = { "en", "uk" };
        static readonly string[] names = { "English", "Українська" };
        public static string Code = "en";

        public static string NameOf(string code) { return names[Array.IndexOf(Codes, code)]; }

        public static string T(string english)
        {
            string s;
            if (Code == "uk" && Ukrainian.TryGetValue(english, out s)) return s;
            return english.StartsWith("of:", StringComparison.Ordinal) ? english.Substring(3) : english;
        }

        // "of:" marks a month name used next to a day number: some languages need another form there.
        public static readonly Dictionary<string, string> Ukrainian = new Dictionary<string, string>
        {
            // widget
            { "Start", "Старт" }, { "Pause", "Пауза" }, { "Today", "Сьогодні" }, { "Calendar", "Календар" },
            { "Hide to tray", "Сховати в трей" }, { "Add a timer", "Додати таймер" },
            { "{0} timers is the maximum", "{0} таймерів це максимум" },
            { "No timers yet.", "Таймерів немає." }, { "Add the first one with +", "Додайте перший кнопкою +" },
            { "Right-click to rename or delete", "Правий клік: перейменувати або видалити" },
            { "Rename\u2026", "Перейменувати\u2026" }, { "Delete\u2026", "Видалити\u2026" }, { "Erase with history\u2026", "Стерти разом з історією\u2026" },
            // tray
            { "paused", "пауза" }, { "Add a timer\u2026", "Додати таймер\u2026" }, { "Show widget", "Показати віджет" }, { "Hide widget", "Сховати віджет" },
            { "Open Excel", "Відкрити Excel" }, { "Language", "Мова" }, { "Start with Windows", "Запускати разом із Windows" }, { "Exit", "Вийти" },
            // timer dialogs
            { "Timer name", "Назва таймера" }, { "New timer", "Новий таймер" }, { "Add", "Додати" }, { "Rename timer", "Перейменувати таймер" },
            { "Save", "Зберегти" }, { "Cancel", "Скасувати" }, { "Delete timer", "Видалити таймер" }, { "Delete", "Видалити" },
            { "Remove \"{0}\" from the widget?", "Видалити «{0}» з віджета?" },
            { "Its time stays in the calendar and in Excel. If you later add a timer with the same name, it continues this history.",
              "Записаний час лишиться в календарі й Excel. Якщо пізніше додати таймер із такою самою назвою, він продовжить цю історію." },
            { "Erase forever", "Стерти назавжди" }, { "Erase", "Стерти" },
            { "Erase \"{0}\" with all its history?", "Стерти «{0}» разом з усією історією?" },
            { "Its Excel column and all its time in the calendar will be gone: {0} (days with entries: {1}). This cannot be undone.",
              "Зникне його колонка в Excel і весь час у календарі: {0} (днів із записами: {1}). Повернути це не можна." },
            { "Enter a timer name.", "Введіть назву таймера." }, { "Timer \"{0}\" already exists.", "Таймер «{0}» уже є." },
            { "A deleted timer with history has this name. To continue it, add a timer with this name using +.",
              "Цю назву має видалений таймер з історією. Щоб продовжити його, додайте таймер із цією назвою через +." },
            // calendar
            { "calendar", "календар" }, { "Month calendar", "Календар місяця" }, { "today", "сьогодні" }, { "TOTAL", "РАЗОМ" }, { "Month total", "За місяць" },
            { "Previous month", "Попередній місяць" }, { "Next month", "Наступний місяць" }, { "Edit time", "Виправити час" },
            { "and {0} more, all in Excel", "та ще {0}, усі в Excel" },
            { "Add a timer on the widget first.", "Спершу додайте таймер на віджеті." }, { "No time on this day.", "Цього дня часу немає." },
            { "Hours:minutes or hours:minutes:seconds, for example 2:35", "Години:хвилини або години:хвилини:секунди, наприклад 2:35" },
            { "Cannot read this time. Example: 2:35 or 2:35:10", "Не можу прочитати час. Приклад: 2:35 або 2:35:10" },
            { "That adds up to more than 24 hours in a day.", "Разом виходить більше 24 годин на день." },
            { "The workbook is open in Excel. It will update once you close it.", "Таблиця відкрита в Excel. Оновиться, коли її закриєте." },
            // messages
            { "Cannot save the data file", "Не вдається зберегти файл даних" },
            { "No program is set up to open .xlsx files.", "Не знайдено програми, яка відкриває файли .xlsx." },
            { "Could not change the startup setting.", "Не вдалося змінити автозапуск." },
            { "The data file was not saved. If you exit now, the latest time may be lost. Exit anyway?",
              "Файл даних не зберігся. Якщо вийти зараз, останній час може загубитися. Усе одно вийти?" },
            { "The data file could not be opened. Nothing was changed, please start the program again.",
              "Не вдалося відкрити файл даних. Нічого не змінено, спробуйте запустити ще раз." },
            { "The data file could not be read, so your time was restored from the backup copy.",
              "Основний файл даних не прочитався, тому час відновлено з резервної копії." },
            { "The data file is damaged and there is no backup copy. The damaged file was kept as",
              "Файл даних пошкоджений, резервної копії немає. Пошкоджений файл збережено як" },
            { "Something went wrong. Details are in the file", "Сталася помилка. Подробиці у файлі" },
            // dates
            { "{1} {0}", "{0} {1}" }, { "{1} {0}, {2}", "{0} {1} {2}" },
            { "Mon", "Пн" }, { "Tue", "Вт" }, { "Wed", "Ср" }, { "Thu", "Чт" }, { "Fri", "Пт" }, { "Sat", "Сб" }, { "Sun", "Нд" },
            { "Monday", "понеділок" }, { "Tuesday", "вівторок" }, { "Wednesday", "середа" }, { "Thursday", "четвер" }, { "Friday", "п\u2019ятниця" },
            { "Saturday", "субота" }, { "Sunday", "неділя" },
            { "January", "Січень" }, { "February", "Лютий" }, { "March", "Березень" }, { "April", "Квітень" }, { "May", "Травень" }, { "June", "Червень" },
            { "July", "Липень" }, { "August", "Серпень" }, { "September", "Вересень" }, { "October", "Жовтень" }, { "November", "Листопад" }, { "December", "Грудень" },
            { "of:January", "січня" }, { "of:February", "лютого" }, { "of:March", "березня" }, { "of:April", "квітня" }, { "of:May", "травня" }, { "of:June", "червня" },
            { "of:July", "липня" }, { "of:August", "серпня" }, { "of:September", "вересня" }, { "of:October", "жовтня" }, { "of:November", "листопада" }, { "of:December", "грудня" },
        };
    }
}
