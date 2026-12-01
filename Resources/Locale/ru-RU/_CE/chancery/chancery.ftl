# Тексты оформлены как канцелярские документы: заголовок, разделители, поля, подпись.
# Тестовая форма «Прошение» удаляется вместе с формами найма.

ce-accounting-desk-slot-name = Бумага
ce-accounting-desk-back = К выбору формы
ce-accounting-desk-requires = Требуется:
ce-accounting-desk-choose = Выберите форму
ce-accounting-desk-none = —
ce-accounting-desk-send = Отправить запрос в империю
ce-accounting-desk-empty = Слот пуст. Вложите в него чистый лист бумаги.
ce-accounting-desk-signed = Форма заверена подписью. Настройки закрыты, изменить их нельзя.
ce-accounting-desk-cert-title = Требуемые подписи
ce-accounting-desk-cert-hint = Достаньте лист из стола, подпишите его пером и вложите обратно.
ce-accounting-desk-cert-ok = Собрано достаточное количество подписей.
ce-accounting-desk-cert-fail = Собрано недостаточно подписей: запрос будет отклонён.

ce-cert-signer-sender = личная подпись заявителя
ce-cert-signer-unchosen = личная подпись жителя, указанного в форме (житель не выбран)
ce-cert-signer-resident = личная подпись: { $name }
ce-cert-all = необходимо всё из перечисленного:
ce-cert-any = достаточно любого из перечисленного:
ce-cert-threshold = { $group }: подписей { $have } из { $need } необходимых (всего { $total })
ce-cert-threshold-empty = { $group }: некому подписывать

ce-chancery-sent = Запрос направлен в Имперскую канцелярию.
ce-chancery-no-record = Вас нет в реестре жителей, запрос не может быть направлен.

ce-chancery-not-by-form-title = Отказ: запрос не принят к рассмотрению
ce-chancery-not-by-form-text =
    {"[head=2]ОТКАЗ[/head]"}
    ────────────────────────────
    {"[bold]Заявитель:[/bold] "}{ $requester }
    ────────────────────────────
    Запрос составлен не по установленной форме и к рассмотрению не принят.
    Повторите обращение на утверждённом бланке.
    ────────────────────────────
    {"[italic]Имперская канцелярия[/italic]"}

ce-chancery-reason-signatures = недостаточно личных подписей
ce-chancery-reason-unknown-form = форма не признана канцелярией
ce-chancery-reason-bad-sum = указана недопустимая сумма
ce-chancery-reason-no-resident = указанный житель не найден или недоступен для выплаты

ce-form-value-empty = не указано

ce-form-category-staff = Кадры
ce-form-category-finance = Финансы
ce-form-category-power = Власть
ce-form-category-medicine = Медицина

ce-form-field-resident = Житель
ce-form-field-job = Профессия
ce-form-field-sum = Сумма

ce-form-petition-description = Прошение о выплате денег жителю из казны. Деньги доставляются жителю почтой в виде монет.
ce-form-petition-requirements = Личная подпись заявителя.
ce-form-petition-name = Прошение
ce-form-petition-paper =
    {"[head=2]ПРОШЕНИЕ[/head]"}
    ────────────────────────────
    {"[bold]Кому:[/bold] "}Имперская канцелярия
    {"[bold]В пользу:[/bold] "}{ $resident }
    {"[bold]Сумма:[/bold] "}{ $sum }
    ────────────────────────────
    Прошу выплатить указанную сумму названному лицу.
    ────────────────────────────
    {"[italic]Личная подпись просителя:[/italic]"}
ce-form-petition-approved-title = Одобрено: { $form }
ce-form-petition-approved-text =
    {"[head=2]УВЕДОМЛЕНИЕ[/head]"}
    ────────────────────────────
    {"[bold]Запрос:[/bold] "}{ $form }
    {"[bold]Заявитель:[/bold] "}{ $requester }
    {"[bold]Решение:[/bold] [color=green]ОДОБРЕНО[/color]"}
    ────────────────────────────
    В пользу { $resident } выплачена сумма { $sum }.
    Выплата доставлена почтой.
    ────────────────────────────
    {"[italic]Имперская канцелярия[/italic]"}
ce-form-petition-rejected-title = Отказано: { $form }
ce-form-petition-rejected-text =
    {"[head=2]УВЕДОМЛЕНИЕ[/head]"}
    ────────────────────────────
    {"[bold]Запрос:[/bold] "}{ $form }
    {"[bold]Заявитель:[/bold] "}{ $requester }
    {"[bold]Решение:[/bold] [color=red]ОТКАЗАНО[/color]"}
    ────────────────────────────
    {"[bold]Основание:[/bold] "}{ $reason }
    ────────────────────────────
    {"[italic]Имперская канцелярия[/italic]"}
