---
tags: [skill-creator]
max_turns: 150
timeout_seconds: 3600
allowed_tools: [Read, Glob, Grep, Skill, Write, Edit, Bash, PowerShell]
---

SCRUM-92: que al leer un CFDI guardemos el folio fiscal (UUID). Ya lo acordamos con el equipo: el lector lo regresa en POST /invoices/read como `fiscal_uuid`, texto o null, sin aviso cuando no viene (PDF y OCR siempre null). En XML está en tfd:TimbreFiscalDigital, atributo UUID, dentro del Complemento. En SIDAPA por ahora solo que el DTO lo reciba; guardarlo en la base y mostrarlo es la SCRUM-93, que va a hacer otra sesión. Hazla completa y súbela.
