ce-form-appoint-governor-name = Назначение губернатора
ce-form-appoint-governor-description = Ставит жителя на пустое место губернатора. Работает, только пока в городе нет губернатора.
ce-form-appoint-governor-requirements-candidate = Личная подпись кандидата.
ce-form-appoint-governor-requirements-support = Больше половины жителей города либо две трети совета глав.
ce-form-appoint-governor-paper =
    {"[head=2]ПРИКАЗ О НАЗНАЧЕНИИ ГУБЕРНАТОРА[/head]"}
    ────────────────────────────
    {"[bold]Адресат:[/bold] "}Имперская канцелярия
    {"[bold]Кандидат:[/bold] "}{ $candidate }
    ────────────────────────────
    Прошу назначить указанное лицо на вакантную должность губернатора.
    ────────────────────────────
    {"[italic]Подписи кандидата и города:[/italic]"}
ce-form-appoint-governor-approved-title = Одобрено: { $form }
ce-form-appoint-governor-approved-text =
    {"[head=2]УВЕДОМЛЕНИЕ[/head]"}
    ────────────────────────────
    {"[bold]Дата:[/bold] "}{ $date }
    {"[bold]Предмет запроса:[/bold] "}{ $form }
    {"[bold]Заявитель:[/bold] "}{ $requester }
    {"[bold]Решение:[/bold] [color=green]ОДОБРЕНО[/color]"}
    ────────────────────────────
    Рассмотрев запрос { $requester }, канцелярия постановила: назначить { $candidate } губернатором.
    ────────────────────────────
    {"[italic]Имперская канцелярия[/italic]"}
ce-form-appoint-governor-rejected-title = Отказано: { $form }
ce-form-appoint-governor-rejected-text =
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

ce-form-overthrow-governor-name = Снятие губернатора
ce-form-overthrow-governor-description = Снимает губернатора, он становится безработным. Можно назвать преемника, иначе место останется пустым и его займёт первый, кто войдёт в раунд из лобби.
ce-form-overthrow-governor-requirements-support = Больше половины жителей города (губернатор в счёт не входит) либо две трети совета глав.
ce-form-overthrow-governor-requirements-successor = Личная подпись преемника, если он назван.
ce-form-overthrow-governor-paper =
    {"[head=2]ПРИКАЗ ОБ ОСВОБОЖДЕНИИ ОТ ДОЛЖНОСТИ ГУБЕРНАТОРА[/head]"}
    ────────────────────────────
    {"[bold]Адресат:[/bold] "}Имперская канцелярия
    {"[bold]Преемник:[/bold] "}{ $successor }
    ────────────────────────────
    Прошу освободить действующего губернатора от должности.
    ────────────────────────────
    {"[italic]Подписи города и преемника:[/italic]"}
ce-form-overthrow-governor-approved-title = Одобрено: { $form }
ce-form-overthrow-governor-approved-text =
    {"[head=2]УВЕДОМЛЕНИЕ[/head]"}
    ────────────────────────────
    {"[bold]Дата:[/bold] "}{ $date }
    {"[bold]Предмет запроса:[/bold] "}{ $form }
    {"[bold]Заявитель:[/bold] "}{ $requester }
    {"[bold]Решение:[/bold] [color=green]ОДОБРЕНО[/color]"}
    ────────────────────────────
    Рассмотрев запрос { $requester }, канцелярия постановила: освободить губернатора от должности; преемник: { $successor }.
    ────────────────────────────
    {"[italic]Имперская канцелярия[/italic]"}
ce-form-overthrow-governor-rejected-title = Отказано: { $form }
ce-form-overthrow-governor-rejected-text =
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

ce-form-transfer-governor-name = Передача должности губернатора
ce-form-transfer-governor-description = Губернатор отдаёт место преемнику и становится безработным.
ce-form-transfer-governor-requirements-governor = Личная подпись губернатора.
ce-form-transfer-governor-requirements-successor = Личная подпись преемника.
ce-form-transfer-governor-paper =
    {"[head=2]ЗАЯВЛЕНИЕ О ПЕРЕДАЧЕ ДОЛЖНОСТИ ГУБЕРНАТОРА[/head]"}
    ────────────────────────────
    {"[bold]Адресат:[/bold] "}Имперская канцелярия
    {"[bold]Преемник:[/bold] "}{ $successor }
    ────────────────────────────
    Передаю свою должность указанному лицу и освобождаюсь от службы.
    ────────────────────────────
    {"[italic]Подписи губернатора и преемника:[/italic]"}
ce-form-transfer-governor-approved-title = Одобрено: { $form }
ce-form-transfer-governor-approved-text =
    {"[head=2]УВЕДОМЛЕНИЕ[/head]"}
    ────────────────────────────
    {"[bold]Дата:[/bold] "}{ $date }
    {"[bold]Предмет запроса:[/bold] "}{ $form }
    {"[bold]Заявитель:[/bold] "}{ $requester }
    {"[bold]Решение:[/bold] [color=green]ОДОБРЕНО[/color]"}
    ────────────────────────────
    Рассмотрев запрос { $requester }, канцелярия постановила: принять передачу должности губернатора; преемник: { $successor }.
    ────────────────────────────
    {"[italic]Имперская канцелярия[/italic]"}
ce-form-transfer-governor-rejected-title = Отказано: { $form }
ce-form-transfer-governor-rejected-text =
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
