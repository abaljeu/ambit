
        UPDATE nodes
        SET text = @text,
            name = @name,
            css_classes = CAST(@css AS jsonb),
            update_time = @update_time,
            kind = @kind,
            document_state = @document_state,
            persist_state = @persist_state,
            persisted_version = @persisted_version,
            changed_version = @changed_version
        WHERE id = @id
        