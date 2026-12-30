import React, { useState } from "react";
import { api, money, today } from "./api";
import { Table, Pick } from "./Shared";
const roles = ["Administrator", "FinanceOfficer", "Parent", "Student"],
  yes = [
    { id: true, name: "Yes" },
    { id: false, name: "No" },
  ],
  number = { numeric: true };
export function AdminPage({ page, d, open }) {
  const [filter, F] = useState("");
  const name = ["name", "Name"],
    full = ["fullName", "Full name"],
    username = ["username", "Username"],
    pw = ["password", "Initial password", "password"],
    grade = ["gradeId", "Grade", d.grades, number];
  const defs = {
    users: [
      "User accounts",
      d.users,
      {
        Username: "username",
        Name: "fullName",
        Role: "role",
        Active: (r) => (r.isActive ? "Yes" : "No"),
      },
      [
        username,
        full,
        ["role", "Role", roles],
        ["isActive", "Active", yes, { bool: true }],
      ],
      { isActive: true },
    ],
    "academic-years": [
      "Academic years",
      d.years,
      {
        Year: "name",
        Start: "startDate",
        End: "endDate",
        Current: (r) => (r.isCurrent ? "Yes" : "No"),
        Terms: (r) =>
          d.terms
            .filter((t) => t.academicYearId === r.academicYearId)
            .map((t) => t.termNumber)
            .join(", "),
      },
      [
        name,
        ["startDate", "Start date", "date"],
        ["endDate", "End date", "date"],
        ["isCurrent", "Make current", yes, { bool: true }],
      ],
      { isCurrent: true },
    ],
    grades: ["Grades", d.grades, { Grade: "name" }, [name]],
    sections: [
      "Sections",
      d.sections,
      { Grade: (r) => d.grade(r.gradeId), Section: "name" },
      [grade, name],
    ],
    students: [
      "Students",
      d.students,
      {
        Number: "studentNo",
        Student: "fullName",
        Grade: (r) => d.grade(r.gradeId),
        Section: (r) => d.sections.find((x) => x.id === r.sectionId)?.name,
        Outstanding: (r) =>
          money(
            d.invoices
              .filter((i) => i.studentId === r.studentId)
              .reduce((s, i) => s + i.balance, 0),
          ),
        Status: "status",
      },
      [
        full,
        ["gender", "Gender", ["Female", "Male"]],
        ["dateOfBirth", "Date of birth", "date", { max: today() }],
        [...grade.slice(0, 3), { numeric: true, clear: "sectionId" }],
        [
          "sectionId",
          "Section",
          (v) => d.sections.filter((x) => x.gradeId === v.gradeId),
          number,
        ],
        ["status", "Status", ["Active", "Withdrawn"]],
        [
          "userId",
          "Student login (optional)",
          d.users
            .filter((u) => u.role === "Student")
            .map((u) => ({ id: u.userId, name: u.username })),
          { numeric: true, optional: true },
        ],
      ],
      { status: "Active" },
    ],
    parents: [
      "Parents",
      d.parents,
      {
        Parent: "fullName",
        Username: "username",
        Phone: "phone",
        Students: (r) =>
          r.studentIds
            .map((id) => d.students.find((s) => s.studentId === id)?.fullName)
            .join(", "),
      },
      [
        full,
        username,
        ["phone", "Phone", "tel"],
        [
          "studentIds",
          "Students · Ctrl to select several",
          d.people,
          { multiple: true },
        ],
      ],
    ],
    "fee-types": ["Fee types", d.types, { Name: "name" }, [name]],
    "fee-items": [
      "Fee items",
      d.fees,
      {
        Grade: (r) => d.grade(r.gradeId),
        Term: (r) => d.term(r.termId),
        Fee: (r) => d.types.find((t) => t.id === r.feeTypeId)?.name,
        Amount: (r) => money(r.amount),
        Due: "dueDate",
      },
      [
        grade,
        ["termId", "Academic year and term", d.periods, number],
        ["feeTypeId", "Fee type", d.types, number],
        ["amount", "Amount (ETB)", "number"],
        ["dueDate", "Due date", "date"],
      ],
    ],
  };
  const [title, rows, columns, fields, initial] = defs[page];
  function edit(row) {
    let create = !row;
    open({
      title: (create ? "Add " : "Edit ") + title.toLowerCase(),
      initial: row || initial,
      fields: fields.concat(
        create && ["users", "parents"].includes(page) ? [pw] : [],
      ),
      save: (v) => api(page, v),
    });
  }
  return (
    <>
      <div className="row">
        <button onClick={() => edit()}>Add record</button>
        {page === "users" && (
          <Pick label="Role" value={filter} items={roles} set={F} />
        )}
        {page === "students" && (
          <Pick label="Grade" value={filter} items={d.grades} set={F} />
        )}
      </div>
      <Table
        name={title}
        rows={rows.filter((r) => !filter || (r.role ?? r.gradeId) == filter)}
        columns={columns}
        actions={(r) => (
          <>
            <button className="light" onClick={() => edit(r)}>
              Edit
            </button>
            {page === "grades" && (
              <button
                className="light"
                onClick={() =>
                  open({
                    title: "Remove " + r.name + "?",
                    submit: "Remove grade",
                    save: () => api("grades/" + r.id, null, "DELETE"),
                  })
                }
              >
                Remove
              </button>
            )}
          </>
        )}
      />
    </>
  );
}
