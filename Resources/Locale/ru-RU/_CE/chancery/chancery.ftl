# Тексты оформлены как канцелярские документы: заголовок, разделители, поля, подпись.

ce-accounting-desk-slot-name = Бумага
ce-accounting-desk-back = К выбору формы
ce-accounting-desk-requires = Требования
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
ce-cert-department-unchosen = заверение отдела: житель или профессия не выбраны либо не относятся ни к одному отделу
ce-cert-department-head = подпись главы отдела «{ $department }»: { $name }
ce-cert-department-staff = У отдела «{ $department }» нет главы, подписи сотрудников: { $have } из { $need } необходимых (всего { $total })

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
ce-chancery-reason-not-hirable = профессия не относится к рабочему отделу или является местом его главы
ce-chancery-reason-is-head = главу отдела меняют формами смены главы
ce-chancery-reason-not-in-department = житель не состоит в отделе
ce-chancery-reason-already-holds = житель уже занимает эту профессию
ce-chancery-reason-job-change-failed = профессию жителя сейчас изменить нельзя

ce-form-value-empty = не указано

ce-form-category-staff = Кадры
ce-form-category-finance = Финансы
ce-form-category-power = Власть
ce-form-category-medicine = Медицина

ce-form-field-resident = Житель
ce-form-field-job = Профессия
ce-form-field-sum = Сумма

ce-form-hire-name = Найм
ce-form-hire-description = Принимает жителя на профессию отдела. Жителя другого отдела переводят без его прежнего главы.
ce-form-hire-requirements-signature = Личная подпись нанимаемого.
ce-form-hire-requirements-department = Заверение главы нового отдела, либо двух третей сотрудников отдела, в случае отсутствия главы.
ce-form-hire-paper =
    {"[head=2]ПРИКАЗ О НАЙМЕ[/head]"}
    ────────────────────────────
    {"[bold]Кому:[/bold] "}Имперская канцелярия
    {"[bold]Нанимаемый:[/bold] "}{ $resident }
    {"[bold]Профессия:[/bold] "}{ $job }
    ────────────────────────────
    Прошу зачислить названное лицо на указанную профессию.
    ────────────────────────────
    {"[italic]Подписи нанимаемого и отдела:[/italic]"}
ce-form-hire-approved-title = Одобрено: { $form }
ce-form-hire-approved-text =
    {"[head=2]УВЕДОМЛЕНИЕ[/head]"}
    ────────────────────────────
    {"[bold]Запрос:[/bold] "}{ $form }
    {"[bold]Заявитель:[/bold] "}{ $requester }
    {"[bold]Решение:[/bold] [color=green]ОДОБРЕНО[/color]"}
    ────────────────────────────
    Согласно запросу от { $requester }, { $resident } принят на профессию: { $job }.
    ────────────────────────────
    {"[italic]Имперская канцелярия[/italic]"}
ce-form-hire-rejected-title = Отказано: { $form }
ce-form-hire-rejected-text =
    {"[head=2]УВЕДОМЛЕНИЕ[/head]"}
    ────────────────────────────
    {"[bold]Запрос:[/bold] "}{ $form }
    {"[bold]Заявитель:[/bold] "}{ $requester }
    {"[bold]Решение:[/bold] [color=red]ОТКАЗАНО[/color]"}
    ────────────────────────────
    {"[bold]Основание:[/bold] "}{ $reason }
    ────────────────────────────
    {"[italic]Имперская канцелярия[/italic]"}

ce-form-fire-name = Увольнение
ce-form-fire-description = Увольняет жителя из его отдела. Уволенный становится безработным, его согласие не нужно.
ce-form-fire-requirements-department = Заверение главы отдела, либо двух третей сотрудников отдела, в случае отсутствия главы.
ce-form-fire-paper =
    {"[head=2]ПРИКАЗ ОБ УВОЛЬНЕНИИ[/head]"}
    ────────────────────────────
    {"[bold]Кому:[/bold] "}Имперская канцелярия
    {"[bold]Увольняемый:[/bold] "}{ $resident }
    ────────────────────────────
    Прошу уволить названное лицо из его отдела.
    ────────────────────────────
    {"[italic]Подпись отдела:[/italic]"}
ce-form-fire-approved-title = Одобрено: { $form }
ce-form-fire-approved-text =
    {"[head=2]УВЕДОМЛЕНИЕ[/head]"}
    ────────────────────────────
    {"[bold]Запрос:[/bold] "}{ $form }
    {"[bold]Заявитель:[/bold] "}{ $requester }
    {"[bold]Решение:[/bold] [color=green]ОДОБРЕНО[/color]"}
    ────────────────────────────
    Согласно запросу от { $requester }, { $resident } уволен и становится безработным.
    ────────────────────────────
    {"[italic]Имперская канцелярия[/italic]"}
ce-form-fire-rejected-title = Отказано: { $form }
ce-form-fire-rejected-text =
    {"[head=2]УВЕДОМЛЕНИЕ[/head]"}
    ────────────────────────────
    {"[bold]Запрос:[/bold] "}{ $form }
    {"[bold]Заявитель:[/bold] "}{ $requester }
    {"[bold]Решение:[/bold] [color=red]ОТКАЗАНО[/color]"}
    ────────────────────────────
    {"[bold]Основание:[/bold] "}{ $reason }
    ────────────────────────────
    {"[italic]Имперская канцелярия[/italic]"}

ce-form-leave-name = Уход по собственному желанию
ce-form-leave-description = Заявитель покидает свой отдел по собственному желанию и становится безработным. Так может уйти и глава отдела, тогда его место остаётся пустым.
ce-form-leave-requirements-signature = Личная подпись заявителя.
ce-form-leave-paper =
    {"[head=2]ЗАЯВЛЕНИЕ[/head]"}
    ────────────────────────────
    {"[bold]Кому:[/bold] "}Имперская канцелярия
    ────────────────────────────
    Прошу освободить меня от службы в отделе по собственному желанию.
    ────────────────────────────
    {"[italic]Личная подпись заявителя:[/italic]"}
ce-form-leave-approved-title = Одобрено: { $form }
ce-form-leave-approved-text =
    {"[head=2]УВЕДОМЛЕНИЕ[/head]"}
    ────────────────────────────
    {"[bold]Запрос:[/bold] "}{ $form }
    {"[bold]Заявитель:[/bold] "}{ $requester }
    {"[bold]Решение:[/bold] [color=green]ОДОБРЕНО[/color]"}
    ────────────────────────────
    { $requester } покинул отдел по собственному желанию и становится безработным.
    ────────────────────────────
    {"[italic]Имперская канцелярия[/italic]"}
ce-form-leave-rejected-title = Отказано: { $form }
ce-form-leave-rejected-text =
    {"[head=2]УВЕДОМЛЕНИЕ[/head]"}
    ────────────────────────────
    {"[bold]Запрос:[/bold] "}{ $form }
    {"[bold]Заявитель:[/bold] "}{ $requester }
    {"[bold]Решение:[/bold] [color=red]ОТКАЗАНО[/color]"}
    ────────────────────────────
    {"[bold]Основание:[/bold] "}{ $reason }
    ────────────────────────────
    {"[italic]Имперская канцелярия[/italic]"}
