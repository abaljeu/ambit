# Chapter: Automatic parse

**Blocked by:** [[send-to-and-from-github.md]].

Directories and their Directory Files enter the Server Graph without a separate command on each Directory. After files land from GitHub, the Server Parse thread runs one-level Directory reconcile on a paced background queue and emits ownership-complete Changes while user Load takes priority. File Nodes stay Unparsed until the user runs Load on demand. Deeper recursive Directory discovery stays deferred while it is too risky for Server load.

## Projects

- [[plan/parse-thread/project.md]] — paced Server Parse thread; one-level Directory reconcile; ownership-complete chunks and linear Replace apply; user Load priority; File Parse stays on demand
