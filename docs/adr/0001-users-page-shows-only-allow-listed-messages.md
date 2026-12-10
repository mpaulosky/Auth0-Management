# The Users page shows only allow-listed failure messages

`UsersListModel`, the Users page's state, maps each known failure code to a fixed message with its own switches (`MessageFor`, `ChangeMessageFor`),
and shows a generic message for any other code, rather than showing the failed `Result`'s message. A failure's message
can carry Auth0's own error text, and the switches keep it off the page whatever a future adapter puts there. An
architecture review suggested removing them as duplication; we keep them, since they are an allow-list, not a
re-mapping.
