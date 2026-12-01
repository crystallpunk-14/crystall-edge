# Texts are styled as chancery documents: heading, dividers, fields, signature.

ce-accounting-desk-slot-name = Paper
ce-accounting-desk-back = Back to forms
ce-accounting-desk-requires = Requirements
ce-accounting-desk-choose = Choose a form
ce-accounting-desk-none = —
ce-accounting-desk-send = Send the request to the Empire
ce-accounting-desk-empty = The slot is empty. Place a clean sheet of paper in it.
ce-accounting-desk-signed = The form is signed. Its settings are locked and cannot be changed.
ce-accounting-desk-cert-title = Required signatures
ce-accounting-desk-cert-hint = Take the sheet out of the desk, sign it with a pen and place it back.
ce-accounting-desk-cert-ok = Enough signatures have been collected.
ce-accounting-desk-cert-fail = Not enough signatures have been collected: the request will be refused.

ce-cert-signer-sender = personal signature of the applicant
ce-cert-signer-unchosen = personal signature of the resident named in the form (no resident chosen)
ce-cert-signer-resident = personal signature: { $name }
ce-cert-all = all of the following are required:
ce-cert-any = any of the following is enough:
ce-cert-threshold = { $group }: { $have } of { $need } required signatures (total { $total })
ce-cert-threshold-empty = { $group }: nobody to sign
ce-cert-department-unchosen = signature of the department: the resident or the job is not chosen, or it belongs to no department
ce-cert-department-head = signature of the head of { $department }: { $name }
ce-cert-department-staff = { $department } has no head, staff signatures: { $have } of { $need } required (total { $total })

ce-chancery-sent = The request has been sent to the Imperial Chancery.
ce-chancery-no-record = You are not in the register of residents, the request cannot be sent.

ce-chancery-not-by-form-title = Refusal: request not accepted for consideration
ce-chancery-not-by-form-text =
    {"[head=2]REFUSAL[/head]"}
    ────────────────────────────
    {"[bold]Applicant:[/bold] "}{ $requester }
    ────────────────────────────
    The request was not drawn up in the established form and is not accepted for consideration.
    Repeat the application on the approved form.
    ────────────────────────────
    {"[italic]Imperial Chancery[/italic]"}

ce-chancery-reason-signatures = not enough personal signatures
ce-chancery-reason-unknown-form = the form is not recognized by the chancery
ce-chancery-reason-bad-sum = the sum is not valid
ce-chancery-reason-no-resident = the resident was not found or cannot receive the payment
ce-chancery-reason-not-hirable = the job is not a place of a working department or is the place of its head
ce-chancery-reason-is-head = the head of a department is changed by the forms of a change of the head
ce-chancery-reason-not-in-department = the resident does not work in a department
ce-chancery-reason-already-holds = the resident already holds this job
ce-chancery-reason-job-change-failed = the job of the resident cannot be changed now

ce-form-value-empty = not specified

ce-form-category-staff = Staff
ce-form-category-finance = Finance
ce-form-category-power = Power
ce-form-category-medicine = Medicine

ce-form-field-resident = Resident
ce-form-field-job = Job
ce-form-field-sum = Sum

ce-form-hire-name = Hiring
ce-form-hire-description = Hires a resident into a job of a department. A resident of another department is moved over without its old head.
ce-form-hire-requirements-signature = Personal signature of the hired resident.
ce-form-hire-requirements-department = Certification of the head of the new department, or two thirds of the department staff if there is no head.
ce-form-hire-paper =
    {"[head=2]HIRING ORDER[/head]"}
    ────────────────────────────
    {"[bold]To:[/bold] "}Imperial Chancery
    {"[bold]Hired:[/bold] "}{ $resident }
    {"[bold]Job:[/bold] "}{ $job }
    ────────────────────────────
    I ask to enter the named person into the stated job.
    ────────────────────────────
    {"[italic]Signatures of the hired and of the department:[/italic]"}
ce-form-hire-approved-title = Approved: { $form }
ce-form-hire-approved-text =
    {"[head=2]NOTICE[/head]"}
    ────────────────────────────
    {"[bold]Request:[/bold] "}{ $form }
    {"[bold]Applicant:[/bold] "}{ $requester }
    {"[bold]Decision:[/bold] [color=green]APPROVED[/color]"}
    ────────────────────────────
    At the request of { $requester }, { $resident } is hired as { $job }.
    ────────────────────────────
    {"[italic]Imperial Chancery[/italic]"}
ce-form-hire-rejected-title = Denied: { $form }
ce-form-hire-rejected-text =
    {"[head=2]NOTICE[/head]"}
    ────────────────────────────
    {"[bold]Request:[/bold] "}{ $form }
    {"[bold]Applicant:[/bold] "}{ $requester }
    {"[bold]Decision:[/bold] [color=red]DENIED[/color]"}
    ────────────────────────────
    {"[bold]Reason:[/bold] "}{ $reason }
    ────────────────────────────
    {"[italic]Imperial Chancery[/italic]"}

ce-form-fire-name = Dismissal
ce-form-fire-description = Dismisses a resident from their department. The dismissed becomes unemployed and needs no consent.
ce-form-fire-requirements-department = Certification of the head of the department, or two thirds of the department staff if there is no head.
ce-form-fire-paper =
    {"[head=2]DISMISSAL ORDER[/head]"}
    ────────────────────────────
    {"[bold]To:[/bold] "}Imperial Chancery
    {"[bold]Dismissed:[/bold] "}{ $resident }
    ────────────────────────────
    I ask to dismiss the named person from their department.
    ────────────────────────────
    {"[italic]Signature of the department:[/italic]"}
ce-form-fire-approved-title = Approved: { $form }
ce-form-fire-approved-text =
    {"[head=2]NOTICE[/head]"}
    ────────────────────────────
    {"[bold]Request:[/bold] "}{ $form }
    {"[bold]Applicant:[/bold] "}{ $requester }
    {"[bold]Decision:[/bold] [color=green]APPROVED[/color]"}
    ────────────────────────────
    At the request of { $requester }, { $resident } is dismissed and becomes unemployed.
    ────────────────────────────
    {"[italic]Imperial Chancery[/italic]"}
ce-form-fire-rejected-title = Denied: { $form }
ce-form-fire-rejected-text =
    {"[head=2]NOTICE[/head]"}
    ────────────────────────────
    {"[bold]Request:[/bold] "}{ $form }
    {"[bold]Applicant:[/bold] "}{ $requester }
    {"[bold]Decision:[/bold] [color=red]DENIED[/color]"}
    ────────────────────────────
    {"[bold]Reason:[/bold] "}{ $reason }
    ────────────────────────────
    {"[italic]Imperial Chancery[/italic]"}

ce-form-leave-name = Resignation
ce-form-leave-description = The applicant leaves their department of their own will and becomes unemployed. A head of a department may do this too, then the place of the head is left empty.
ce-form-leave-requirements-signature = Personal signature of the applicant.
ce-form-leave-paper =
    {"[head=2]RESIGNATION[/head]"}
    ────────────────────────────
    {"[bold]To:[/bold] "}Imperial Chancery
    ────────────────────────────
    I ask to release me from my department of my own will.
    ────────────────────────────
    {"[italic]Personal signature of the applicant:[/italic]"}
ce-form-leave-approved-title = Approved: { $form }
ce-form-leave-approved-text =
    {"[head=2]NOTICE[/head]"}
    ────────────────────────────
    {"[bold]Request:[/bold] "}{ $form }
    {"[bold]Applicant:[/bold] "}{ $requester }
    {"[bold]Decision:[/bold] [color=green]APPROVED[/color]"}
    ────────────────────────────
    { $requester } has left the department of their own will and is now unemployed.
    ────────────────────────────
    {"[italic]Imperial Chancery[/italic]"}
ce-form-leave-rejected-title = Denied: { $form }
ce-form-leave-rejected-text =
    {"[head=2]NOTICE[/head]"}
    ────────────────────────────
    {"[bold]Request:[/bold] "}{ $form }
    {"[bold]Applicant:[/bold] "}{ $requester }
    {"[bold]Decision:[/bold] [color=red]DENIED[/color]"}
    ────────────────────────────
    {"[bold]Reason:[/bold] "}{ $reason }
    ────────────────────────────
    {"[italic]Imperial Chancery[/italic]"}
