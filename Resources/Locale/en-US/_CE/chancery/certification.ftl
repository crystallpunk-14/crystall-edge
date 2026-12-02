ce-cert-signer-sender = the applicant
ce-cert-signer-unchosen = no resident is chosen in the form
ce-cert-signer-resident = personal signature
ce-cert-signer-optional = no successor is named: no signature needed
ce-cert-threshold-empty = { $group }: nobody to sign
ce-cert-department-unchosen = the resident or the job is not chosen, or it belongs to no department
ce-cert-department-head = the head of { $department }
ce-cert-department-staff = the staff of { $department }, which has no head
ce-cert-department-empty = { $department } has neither a head nor staff
ce-cert-target-head = the resident named in the form leads a department
ce-cert-target-ordinary = the resident named in the form neither leads a department nor is the governor
ce-cert-target-governor = the resident named in the form is the governor
ce-cert-head-vacant = the place of the head of { $department } is empty
ce-cert-group-hospital = the staff of the Hospital
ce-cert-group-department-staff = the staff of the department
ce-cert-group-residents = the residents of the city
ce-cert-governor-exists = the city has a governor
ce-cert-governor-absent = the city has no governor
ce-cert-governor-signed = the governor
ce-cert-governor-vacant = the place of the governor is empty
ce-cert-council = votes of the departments
ce-cert-council-empty = the city has no department with staff
ce-cert-ref-loop = the certification rule refers to itself

# Names of the ways of certification, cards in the desk window.
ce-cert-title-department = Department
ce-cert-title-governor = Governor
ce-cert-title-no-governor = Without a governor
ce-cert-title-staff = Department staff
ce-cert-title-petition = City petition
ce-cert-title-council = Council of heads
ce-cert-title-warden = Hospital Warden
ce-cert-title-hospital-staff = Hospital staff
ce-cert-title-target-ordinary = If the resident is ordinary
ce-cert-title-target-head = If the resident leads a department
ce-cert-title-target-governor = If the resident is the governor

# Desk window.
ce-cert-done = Enough signatures
ce-cert-impossible = The form cannot be certified now
ce-cert-missing = Missing: { $count ->
    [one] { $count } signature
   *[other] { $count } signatures
}
ce-cert-required = Required
ce-cert-needed = Needed
ce-cert-one-of = And one of the ways
ce-cert-way = Way { $number }
ce-cert-way-done = done
ce-cert-way-dead = not possible
ce-cert-way-left = { $count ->
    [one] { $count } more signature
   *[other] { $count } more signatures
}
ce-cert-progress = { $text }: { $have } of { $need }
ce-cert-signer = { $text }:
