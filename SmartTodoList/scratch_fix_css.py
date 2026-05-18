file_path = r"f:\DOCUMENTS\B.TECH DOCS\Term II ABHAY BHISE\WADAD\wadad project\SmartTodoList\SmartTodoList\wwwroot\css\site.css"

with open(file_path, "r", encoding="utf-8") as f:
    content = f.read()

for query in ["sidebar-user", "user-avatar", "logout-btn", "Online"]:
    count = content.count(query)
    print(f"Query '{query}' found {count} times.")
