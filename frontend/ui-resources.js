(function (root) {
  "use strict";

  const resources = {
    "uk-UA": {
      "common.loading": "Завантаження…",
      "common.apiError": "Помилка {status}{detail}",
      "common.apiUnavailable": "Не вдалося завантажити дані. Перевірте, що API запущено ({api}). {error}",
      "common.price": "{value}",
      "common.currency": "грн",
      "common.phonePlaceholder": "+380 XX XXX XX XX",
      "common.phoneError": "Введіть телефон у форматі +380 XX XXX XX XX",
      "common.dateFormat": "ДД.ММ.РРРР",
      "common.locale": "uk-UA",
      "common.status.pending": "Очікує оплати",
      "common.status.paid": "Оплачено",
      "common.status.cancelled": "Скасовано",
      "common.duration.hours": "{value} год",
      "common.duration.minutes": "{value} хв",
      "common.duration.separator": " ",
      "common.details": "Детальніше",
      "common.tickets": "Квитки",
      "common.toCatalog": "До каталогу",
      "common.row": "Ряд {row}",
      "common.seat": "місце",
      "common.seats": "місця",
      "common.status.reserved": "заброньовано",
      "common.status.available": "вільне",
      "common.status.paidShort": "оплачено",
      "common.status.yourChoice": "Ваш вибір",
      "common.orderPrefix": "ПТ-",
      "common.steps.seats": "Вибір місць",
      "common.steps.contact": "Контакти",
      "common.steps.payment": "Оплата",
      "common.steps.ticket": "Квиток",
      "common.brand": "Показ тіней",
      "nav.movies": "Фільми",
      "nav.nowShowing": "Зараз у прокаті",
      "nav.comingSoon": "Скоро у прокаті",
      "nav.schedule": "Розклад сеансів",
      "nav.upcoming": "Незабаром у кіно",
      "nav.requests": "Заявки",
      "nav.admin": "Адмін-панель",
      "nav.search": "Пошук фільмів",
      "nav.privateShow": "Приватний показ",
      "nav.signIn": "Увійти",
      "nav.register": "Реєстрація",
      "nav.myProfile": "Мій профіль",
      "footer.description": "Найкращий кінотеатр у місті з сучасним обладнанням та комфортними залами.",
      "footer.contacts": "Контакти",
      "footer.location": "м. Чернівці",
      "footer.navigation": "Навігація",
      "footer.bookTicket": "Забронювати квиток",
      "footer.about": "Про нас",
      "footer.social": "Соціальні мережі",
      "footer.copyright": "© 2026 Показ тіней. Усі права захищено.",
      "booking.title": "Бронювання — Показ тіней",
      "booking.noSessions": "Для цього фільму поки немає сеансів.",
      "booking.sessionStarted": "Обраний сеанс уже розпочався. Оберіть інший майбутній сеанс.",
      "booking.chooseAnotherSession": "Обрати інший сеанс",
      "booking.parameters": "Оберіть параметри",
      "booking.date": "Дата",
      "booking.time": "Час",
      "booking.ticketType": "Тип квитка",
      "booking.screen": "ЕКРАН",
      "booking.legend.free": "Вільне",
      "booking.legend.reserved": "Заброньовано",
      "booking.legend.paid": "Оплачено",
      "booking.legend.selected": "Ваш вибір",
      "booking.ticketContacts": "Контакти для квитка",
      "booking.phone": "Телефон*",
      "booking.saveContact": "Зберегти дані для наступних замовлень",
      "booking.summary": "Підсумок бронювання",
      "booking.film": "Фільм",
      "booking.location": "Локація",
      "booking.seats": "Місця",
      "booking.serviceFee": "Сервісний збір",
      "booking.total": "Всього:",
      "booking.pay": "Перейти до оплати",
      "booking.holdHint": "Місця фіксуються на 10 хвилин, коли переходите до оплати",
      "booking.maxSeats": "Максимум {count} місць за замовлення",
      "booking.invalidEmail": "Введіть коректний email",
      "booking.bookingFailed": "Не вдалося забронювати",
      "booking.seat.reserved": "Місце вже заброньовано.",
      "booking.seat.paid": "Місце вже оплачено.",
      "booking.today": "Сьогодні, ",
      "booking.standard": "Стандарт",
      "booking.vip": "VIP",
      "booking.seatLabel": "Ряд {row}, місце {seat}{vip}{status}",
      "booking.seat.vip": ", VIP",
      "booking.maxReservation": "Максимум місць за одне замовлення: {count}"
    }
  };

  function text(key, values = {}, locale = "uk-UA") {
    const value = resources[locale]?.[key];
    if (value === undefined) throw new Error(`Missing UI resource: ${locale}.${key}`);
    return value.replace(/\{([a-zA-Z][a-zA-Z0-9]*)\}/g, (_, name) => String(values[name] ?? ""));
  }

  function validDate(value) {
    const date = value instanceof Date ? value : new Date(value);
    return Number.isNaN(date.getTime()) ? null : date;
  }

  function date(value, locale = "uk-UA") {
    const parsed = validDate(value);
    if (!parsed) return "";
    return new Intl.DateTimeFormat(locale, { day: "2-digit", month: "2-digit", year: "numeric" }).format(parsed);
  }

  function time(value, locale = "uk-UA") {
    const parsed = validDate(value);
    if (!parsed) return "";
    return new Intl.DateTimeFormat(locale, { hour: "2-digit", minute: "2-digit" }).format(parsed);
  }

  function money(value, locale = "uk-UA") {
    const amount = Number(value);
    if (!Number.isFinite(amount)) return "";
    return new Intl.NumberFormat(locale, { style: "currency", currency: "UAH", maximumFractionDigits: 2 }).format(amount);
  }

  function phone(value) {
    const digits = String(value ?? "").replace(/\D/g, "");
    const normalized = digits.startsWith("380") ? digits.slice(3) : digits.startsWith("0") ? digits.slice(1) : digits;
    if (normalized.length !== 9) return String(value ?? "");
    return `+380 ${normalized.slice(0, 2)} ${normalized.slice(2, 5)} ${normalized.slice(5, 7)} ${normalized.slice(7, 9)}`;
  }

  function formatDateTime(value, locale = "uk-UA") {
    const day = date(value, locale);
    const clock = time(value, locale);
    return day && clock ? `${day} ${clock}` : "";
  }

  function attribute(key, values = {}, locale = "uk-UA") {
    return text(key, values, locale).replace(/[&<>"']/g, character => ({
      "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;"
    })[character]);
  }

  function registerResources(locale, dictionary) {
    resources[locale] ??= {};
    Object.assign(resources[locale], dictionary);
  }

  function translatePage(rootNode = document) {
    const tokenPattern = /__UIR_([a-f0-9]{10})__/g;
    const resolve = value => value.replace(tokenPattern, (_, id) => text(`auto.${id}`));
    const walker = document.createTreeWalker(rootNode, NodeFilter.SHOW_TEXT);
    while (walker.nextNode()) {
      const node = walker.currentNode;
      if (node.parentElement?.closest("script,style")) continue;
      if (node.nodeValue.includes("__UIR_")) node.nodeValue = resolve(node.nodeValue);
    }
    rootNode.querySelectorAll?.("*").forEach(element => {
      for (const { name, value } of [...element.attributes]) {
        if (value.includes("__UIR_")) element.setAttribute(name, resolve(value));
      }
    });
  }

  root.uiResources = Object.freeze({ text, date, time, money, phone, formatDateTime, attribute, registerResources, translatePage, resources });
  if (typeof document !== "undefined") {
    if (document.readyState === "loading") document.addEventListener("DOMContentLoaded", () => translatePage());
    else translatePage();
  }
})(window);
