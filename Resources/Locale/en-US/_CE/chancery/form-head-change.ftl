ce-form-overthrow-name = Removal of a department head
ce-form-overthrow-description = Removes the head of a department. The former head becomes unemployed. A successor can be named, otherwise the place stays empty.
ce-form-overthrow-requirements-governor = If the city has a governor: the personal signature of the governor, there is no other way.
ce-form-overthrow-requirements-staff = If there is no governor: two thirds of the department staff, the head does not count, a named successor from the department counts. Or more than half of the residents of the city.
ce-form-overthrow-requirements-successor = Personal signature of the successor, if one is named.
ce-form-overthrow-paper =
    {"[head=2]OVERTHROW OF THE HEAD[/head]"}
    ────────────────────────────
    {"[bold]To:[/bold] "}Imperial Chancery
    {"[bold]Head:[/bold] "}{ $head }
    {"[bold]Successor:[/bold] "}{ $successor }
    ────────────────────────────
    I ask to remove the named head and to make them unemployed.
    ────────────────────────────
    {"[italic]Signatures of the department and of the successor:[/italic]"}
ce-form-overthrow-approved-title = Approved: { $form }
ce-form-overthrow-approved-text =
    {"[head=2]NOTICE[/head]"}
    ────────────────────────────
    {"[bold]Date:[/bold] "}{ $date }
    {"[bold]Request:[/bold] "}{ $form }
    {"[bold]Applicant:[/bold] "}{ $requester }
    {"[bold]Decision:[/bold] [color=green]APPROVED[/color]"}
    ────────────────────────────
    By request of { $requester }, { $head } is removed from the place of the head. Successor: { $successor }.
    ────────────────────────────
    {"[italic]Imperial Chancery[/italic]"}
ce-form-overthrow-rejected-title = Denied: { $form }
ce-form-overthrow-rejected-text =
    {"[head=2]NOTICE[/head]"}
    ────────────────────────────
    {"[bold]Date:[/bold] "}{ $date }
    {"[bold]Request:[/bold] "}{ $form }
    {"[bold]Applicant:[/bold] "}{ $requester }
    {"[bold]Decision:[/bold] [color=red]DENIED[/color]"}
    ────────────────────────────
    {"[bold]Reason:[/bold] "}{ $reason }
    ────────────────────────────
    {"[italic]Imperial Chancery[/italic]"}

ce-form-appoint-name = Appointment of a head
ce-form-appoint-description = Puts a resident on the empty place of the head of a department.
ce-form-appoint-requirements-candidate = Personal signature of the candidate.
ce-form-appoint-requirements-governor = If the city has a governor: the personal signature of the governor, there is no other way.
ce-form-appoint-requirements-staff = If there is no governor: two thirds of the department staff, or more than half of the residents of the city.
ce-form-appoint-paper =
    {"[head=2]APPOINTMENT OF A HEAD[/head]"}
    ────────────────────────────
    {"[bold]To:[/bold] "}Imperial Chancery
    {"[bold]Candidate:[/bold] "}{ $candidate }
    {"[bold]Job:[/bold] "}{ $job }
    ────────────────────────────
    I ask to appoint the named person to the empty place of the head.
    ────────────────────────────
    {"[italic]Signatures of the candidate and of the department:[/italic]"}
ce-form-appoint-approved-title = Approved: { $form }
ce-form-appoint-approved-text =
    {"[head=2]NOTICE[/head]"}
    ────────────────────────────
    {"[bold]Date:[/bold] "}{ $date }
    {"[bold]Request:[/bold] "}{ $form }
    {"[bold]Applicant:[/bold] "}{ $requester }
    {"[bold]Decision:[/bold] [color=green]APPROVED[/color]"}
    ────────────────────────────
    By request of { $requester }, { $candidate } is appointed as { $job }.
    ────────────────────────────
    {"[italic]Imperial Chancery[/italic]"}
ce-form-appoint-rejected-title = Denied: { $form }
ce-form-appoint-rejected-text =
    {"[head=2]NOTICE[/head]"}
    ────────────────────────────
    {"[bold]Date:[/bold] "}{ $date }
    {"[bold]Request:[/bold] "}{ $form }
    {"[bold]Applicant:[/bold] "}{ $requester }
    {"[bold]Decision:[/bold] [color=red]DENIED[/color]"}
    ────────────────────────────
    {"[bold]Reason:[/bold] "}{ $reason }
    ────────────────────────────
    {"[italic]Imperial Chancery[/italic]"}

ce-form-transfer-name = Handover of the post
ce-form-transfer-description = The head gives the place to a successor and becomes unemployed.
ce-form-transfer-requirements-head = Personal signature of the head.
ce-form-transfer-requirements-successor = Personal signature of the successor.
ce-form-transfer-paper =
    {"[head=2]HANDOVER OF THE POST[/head]"}
    ────────────────────────────
    {"[bold]To:[/bold] "}Imperial Chancery
    {"[bold]Successor:[/bold] "}{ $successor }
    ────────────────────────────
    I hand over my place to the named person and become unemployed.
    ────────────────────────────
    {"[italic]Signatures of the head and of the successor:[/italic]"}
ce-form-transfer-approved-title = Approved: { $form }
ce-form-transfer-approved-text =
    {"[head=2]NOTICE[/head]"}
    ────────────────────────────
    {"[bold]Date:[/bold] "}{ $date }
    {"[bold]Request:[/bold] "}{ $form }
    {"[bold]Applicant:[/bold] "}{ $requester }
    {"[bold]Decision:[/bold] [color=green]APPROVED[/color]"}
    ────────────────────────────
    By request of { $requester }, the post of the head is handed over to { $successor }.
    ────────────────────────────
    {"[italic]Imperial Chancery[/italic]"}
ce-form-transfer-rejected-title = Denied: { $form }
ce-form-transfer-rejected-text =
    {"[head=2]NOTICE[/head]"}
    ────────────────────────────
    {"[bold]Date:[/bold] "}{ $date }
    {"[bold]Request:[/bold] "}{ $form }
    {"[bold]Applicant:[/bold] "}{ $requester }
    {"[bold]Decision:[/bold] [color=red]DENIED[/color]"}
    ────────────────────────────
    {"[bold]Reason:[/bold] "}{ $reason }
    ────────────────────────────
    {"[italic]Imperial Chancery[/italic]"}
