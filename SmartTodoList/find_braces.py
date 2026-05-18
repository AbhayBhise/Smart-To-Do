import docx

doc = docx.Document("WADA Project_Report.docx")

print("--- Paragraphs containing <<, >>, [, ], branch ---")
for idx, p in enumerate(doc.paragraphs):
    txt = p.text
    if any(term in txt for term in ["<<", ">>", "[", "]", "branch", "Branch"]):
        print(f"P{idx}: {txt}")
