using System.Text.Encodings.Web;

namespace PokazTiney.Api.Services;

public static class EmailTemplates
{
    public static (string Subject, string Html) PasswordReset(string link) =>
        ("Відновлення пароля", $"<p>Щоб створити новий пароль, відкрийте посилання протягом 30 хвилин:</p><p><a href=\"{HtmlEncoder.Default.Encode(link)}\">Відновити пароль</a></p>");

    public static (string Subject, string Html) Invitation(string link) =>
        ("Запрошення до Показ тіней", $"<p>Для завершення реєстрації створіть пароль за посиланням (діє 30 хвилин):</p><p><a href=\"{HtmlEncoder.Default.Encode(link)}\">Створити пароль</a></p>");

    public static (string Subject, string Html) TicketOrder(string number, string movieTitle, IEnumerable<string> seats, DateTime startTime)
    {
        var safeTitle = HtmlEncoder.Default.Encode(movieTitle);
        var safeSeats = HtmlEncoder.Default.Encode(string.Join(", ", seats));
        var safeNumber = HtmlEncoder.Default.Encode(number);
        return ($"Квитки за замовленням {safeNumber}", $"<p>Дякуємо за оплату квитків на фільм <b>{safeTitle}</b>.</p><p>Замовлення: {safeNumber}<br>Місця: {safeSeats}<br>Початок сеансу: {startTime:dd.MM.yyyy HH:mm}</p>");
    }

    public static (string Subject, string Html) RequestDecision(string contactName, int requestId, bool rejected, string? reason)
    {
        var safeName = HtmlEncoder.Default.Encode(contactName);
        var safeNumber = $"ЗП-{requestId:D4}";
        var safeReason = string.IsNullOrWhiteSpace(reason) ? "" : $"<p><b>Причина:</b> {HtmlEncoder.Default.Encode(reason)}</p>";
        var decision = rejected ? "відхилено" : "підтверджено";
        return ($"Заявка {safeNumber}: {decision}", $"<p>Вітаємо, {safeName}!</p><p>Вашу заявку {safeNumber} на мобільний показ {decision}.</p>{safeReason}<p>Команда «Показ тіней»</p>");
    }

    public static (string Subject, string Html) RequestTimeProposal(string contactName, int requestId, string proposedDate)
    {
        var safeName = HtmlEncoder.Default.Encode(contactName);
        var safeNumber = HtmlEncoder.Default.Encode($"ЗП-{requestId:D4}");
        var safeDate = HtmlEncoder.Default.Encode(proposedDate);
        return ($"Заявка {safeNumber}: запропоновано інший час",
            $"<p>Вітаємо, {safeName}!</p><p>Для заявки {safeNumber} запропоновано інший час показу: <b>{safeDate} (за київським часом)</b>.</p><p>Будь ласка, зв’яжіться з нами, щоб підтвердити час.</p><p>Команда «Показ тіней»</p>");
    }

    public static (string Subject, string Html) NewCorporateRequest(int requestId, DateTime desiredDate,
        int guestsCount, string location, string? movieTitle)
    {
        var number = HtmlEncoder.Default.Encode($"ЗП-{requestId:D4}");
        var safeLocation = HtmlEncoder.Default.Encode(location);
        var safeMovie = string.IsNullOrWhiteSpace(movieTitle) ? "не обрано" : HtmlEncoder.Default.Encode(movieTitle);
        var subject = $"Нова заявка на мобільний показ {number}";
        var body = $"<p>Надійшла нова заявка на мобільний показ.</p><p>Номер: {number}<br>Дата: {desiredDate:dd.MM.yyyy HH:mm}<br>Глядачів: {guestsCount}<br>Локація: {safeLocation}<br>Фільм: {safeMovie}</p>";
        return (subject, body);
    }

    public static (string Subject, string Html) RefundPending(string orderNumber, decimal amount, string? error)
    {
        var safeOrder = HtmlEncoder.Default.Encode(orderNumber);
        var safeError = HtmlEncoder.Default.Encode(string.IsNullOrWhiteSpace(error) ? "LiqPay did not confirm the refund." : error);
        return ($"Потрібна перевірка повернення коштів: {safeOrder}",
            $"<p>Автоматичне повернення для замовлення <b>{safeOrder}</b> очікує перевірки.</p><p>Сума: {amount:0.00} UAH</p><p>Відповідь шлюзу: {safeError}</p>");
    }
}
