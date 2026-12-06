
        UPDATE nodes
        SET persist_state = @persist_state,
            persisted_version = @persisted_version,
            changed_version = @changed_version
        WHERE id = @id
        