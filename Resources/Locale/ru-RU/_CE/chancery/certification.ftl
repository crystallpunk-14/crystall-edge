ce-cert-signer-sender = заявитель
ce-cert-signer-unchosen = житель, указанный в форме, не выбран
ce-cert-signer-resident = личная подпись
ce-cert-signer-optional = преемник не назван: его подпись не нужна
ce-cert-threshold-empty = { $group }: некому подписывать
ce-cert-department-unchosen = житель или профессия не выбраны либо не относятся ни к одному отделу
ce-cert-department-head = глава отдела «{ $department }»
ce-cert-department-staff = сотрудники отдела «{ $department }», у которого нет главы
ce-cert-department-empty = в отделе «{ $department }» нет ни главы, ни сотрудников
ce-cert-target-head = житель, указанный в форме, возглавляет отдел
ce-cert-target-ordinary = житель, указанный в форме, не возглавляет отдел и не является губернатором
ce-cert-target-governor = житель, указанный в форме, является губернатором
ce-cert-head-vacant = место главы отдела «{ $department }» пусто
ce-cert-group-hospital = сотрудники Госпиталя
ce-cert-group-department-staff = сотрудники отдела
ce-cert-group-residents = жители города
ce-cert-governor-exists = в городе есть губернатор
ce-cert-governor-absent = в городе нет губернатора
ce-cert-governor-signed = губернатор
ce-cert-governor-vacant = место губернатора пусто
ce-cert-council = голоса отделов
ce-cert-council-empty = в городе нет ни одного отдела с сотрудниками
ce-cert-ref-loop = правило заверения ссылается само на себя

# Названия способов заверения, карточки в окне стола.
ce-cert-title-department = Заверение отдела
ce-cert-title-governor = Губернатор
ce-cert-title-no-governor = Без губернатора
ce-cert-title-staff = Сотрудники отдела
ce-cert-title-petition = Петиция горожан
ce-cert-title-council = Совет глав
ce-cert-title-warden = Смотритель Госпиталя
ce-cert-title-hospital-staff = Персонал Госпиталя
ce-cert-title-target-ordinary = Если житель рядовой
ce-cert-title-target-head = Если житель — глава отдела
ce-cert-title-target-governor = Если житель — губернатор

# Окно стола.
ce-cert-done = Подписей достаточно
ce-cert-impossible = Форму сейчас нельзя заверить
ce-cert-missing = Не хватает: { $count ->
    [one] { $count } подпись
    [few] { $count } подписи
   *[other] { $count } подписей
}
ce-cert-required = Обязательно
ce-cert-needed = Нужно
ce-cert-one-of = И один из способов
ce-cert-way = Способ { $number }
ce-cert-way-done = готово
ce-cert-way-dead = не подходит
ce-cert-way-left = ещё { $count ->
    [one] { $count } подпись
    [few] { $count } подписи
   *[other] { $count } подписей
}
ce-cert-progress = { $text }: { $have } из { $need }
ce-cert-signer = { $text }:
