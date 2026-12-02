ce-form-overthrow-name = Отстранение главы отдела
ce-form-overthrow-description = Снимает главу отдела. Прежний глава становится безработным. Можно назвать преемника, иначе место останется пустым.
ce-form-overthrow-requirements-governor = Если в городе есть губернатор: личная подпись губернатора, других путей нет.
ce-form-overthrow-requirements-staff = Если губернатора нет: две трети сотрудников отдела, глава в счёт не входит, названный преемник из отдела входит в счёт. Либо больше половины жителей города.
ce-form-overthrow-requirements-successor = Личная подпись преемника, если он назван.
ce-form-overthrow-paper =
    {"[head=2]ПРИКАЗ ОБ ОСВОБОЖДЕНИИ ОТ ДОЛЖНОСТИ ГЛАВЫ[/head]"}
    ────────────────────────────
    {"[bold]Адресат:[/bold] "}Имперская канцелярия
    {"[bold]Глава:[/bold] "}{ $head }
    {"[bold]Преемник:[/bold] "}{ $successor }
    ────────────────────────────
    Прошу освободить указанное лицо от должности главы отдела.
    ────────────────────────────
    {"[italic]Подписи отдела и преемника:[/italic]"}
ce-form-overthrow-approved-title = Одобрено: { $form }
ce-form-overthrow-approved-text =
    {"[head=2]УВЕДОМЛЕНИЕ[/head]"}
    ────────────────────────────
    {"[bold]Дата:[/bold] "}{ $date }
    {"[bold]Предмет запроса:[/bold] "}{ $form }
    {"[bold]Заявитель:[/bold] "}{ $requester }
    {"[bold]Решение:[/bold] [color=green]ОДОБРЕНО[/color]"}
    ────────────────────────────
    Рассмотрев запрос { $requester }, канцелярия постановила: освободить { $head } от должности главы отдела; преемник: { $successor }.
    ────────────────────────────
    {"[italic]Имперская канцелярия[/italic]"}
ce-form-overthrow-rejected-title = Отказано: { $form }
ce-form-overthrow-rejected-text =
    {"[head=2]УВЕДОМЛЕНИЕ[/head]"}
    ────────────────────────────
    {"[bold]Дата:[/bold] "}{ $date }
    {"[bold]Предмет запроса:[/bold] "}{ $form }
    {"[bold]Заявитель:[/bold] "}{ $requester }
    {"[bold]Решение:[/bold] [color=red]ОТКАЗАНО[/color]"}
    ────────────────────────────
    {"[bold]Основание:[/bold] "}{ $reason }
    ────────────────────────────
    {"[italic]Имперская канцелярия[/italic]"}

ce-form-appoint-name = Назначение главы
ce-form-appoint-description = Ставит жителя на пустое место главы отдела.
ce-form-appoint-requirements-candidate = Личная подпись кандидата.
ce-form-appoint-requirements-governor = Если в городе есть губернатор: личная подпись губернатора, других путей нет.
ce-form-appoint-requirements-staff = Если губернатора нет: две трети сотрудников отдела либо больше половины жителей города.
ce-form-appoint-paper =
    {"[head=2]ПРИКАЗ О НАЗНАЧЕНИИ ГЛАВЫ ОТДЕЛА[/head]"}
    ────────────────────────────
    {"[bold]Адресат:[/bold] "}Имперская канцелярия
    {"[bold]Кандидат:[/bold] "}{ $candidate }
    {"[bold]Профессия:[/bold] "}{ $job }
    ────────────────────────────
    Прошу назначить указанное лицо на вакантную должность главы отдела.
    ────────────────────────────
    {"[italic]Подписи кандидата и отдела:[/italic]"}
ce-form-appoint-approved-title = Одобрено: { $form }
ce-form-appoint-approved-text =
    {"[head=2]УВЕДОМЛЕНИЕ[/head]"}
    ────────────────────────────
    {"[bold]Дата:[/bold] "}{ $date }
    {"[bold]Предмет запроса:[/bold] "}{ $form }
    {"[bold]Заявитель:[/bold] "}{ $requester }
    {"[bold]Решение:[/bold] [color=green]ОДОБРЕНО[/color]"}
    ────────────────────────────
    Рассмотрев запрос { $requester }, канцелярия постановила: назначить { $candidate } на должность «{ $job }».
    ────────────────────────────
    {"[italic]Имперская канцелярия[/italic]"}
ce-form-appoint-rejected-title = Отказано: { $form }
ce-form-appoint-rejected-text =
    {"[head=2]УВЕДОМЛЕНИЕ[/head]"}
    ────────────────────────────
    {"[bold]Дата:[/bold] "}{ $date }
    {"[bold]Предмет запроса:[/bold] "}{ $form }
    {"[bold]Заявитель:[/bold] "}{ $requester }
    {"[bold]Решение:[/bold] [color=red]ОТКАЗАНО[/color]"}
    ────────────────────────────
    {"[bold]Основание:[/bold] "}{ $reason }
    ────────────────────────────
    {"[italic]Имперская канцелярия[/italic]"}

ce-form-transfer-name = Передача должности
ce-form-transfer-description = Глава отдаёт место преемнику и становится безработным.
ce-form-transfer-requirements-head = Личная подпись главы.
ce-form-transfer-requirements-successor = Личная подпись преемника.
ce-form-transfer-paper =
    {"[head=2]ЗАЯВЛЕНИЕ О ПЕРЕДАЧЕ ДОЛЖНОСТИ[/head]"}
    ────────────────────────────
    {"[bold]Адресат:[/bold] "}Имперская канцелярия
    {"[bold]Преемник:[/bold] "}{ $successor }
    ────────────────────────────
    Передаю свою должность указанному лицу и освобождаюсь от службы.
    ────────────────────────────
    {"[italic]Подписи главы и преемника:[/italic]"}
ce-form-transfer-approved-title = Одобрено: { $form }
ce-form-transfer-approved-text =
    {"[head=2]УВЕДОМЛЕНИЕ[/head]"}
    ────────────────────────────
    {"[bold]Дата:[/bold] "}{ $date }
    {"[bold]Предмет запроса:[/bold] "}{ $form }
    {"[bold]Заявитель:[/bold] "}{ $requester }
    {"[bold]Решение:[/bold] [color=green]ОДОБРЕНО[/color]"}
    ────────────────────────────
    Рассмотрев запрос { $requester }, канцелярия постановила: принять передачу должности главы отдела; преемник: { $successor }.
    ────────────────────────────
    {"[italic]Имперская канцелярия[/italic]"}
ce-form-transfer-rejected-title = Отказано: { $form }
ce-form-transfer-rejected-text =
    {"[head=2]УВЕДОМЛЕНИЕ[/head]"}
    ────────────────────────────
    {"[bold]Дата:[/bold] "}{ $date }
    {"[bold]Предмет запроса:[/bold] "}{ $form }
    {"[bold]Заявитель:[/bold] "}{ $requester }
    {"[bold]Решение:[/bold] [color=red]ОТКАЗАНО[/color]"}
    ────────────────────────────
    {"[bold]Основание:[/bold] "}{ $reason }
    ────────────────────────────
    {"[italic]Имперская канцелярия[/italic]"}
