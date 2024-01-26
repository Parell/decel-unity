Make direction into there own 3d gimbal sphere

        Vector3d velocity = body.RelitiveVelocity(body.localBody.bodyData);

        currentPointer.position = body.transform.forward * distance + body.transform.position;
        progradePointer.position = (Vector3)velocity.normalized * distance + body.transform.position;
        retrogradePointer.position = -(Vector3)velocity.normalized * distance + body.transform.position;

        if (velocity.magnitude > 1)
        {
            progradePointer.gameObject.SetActive(true);
            retrogradePointer.gameObject.SetActive(true);
        }
        else
        {
            progradePointer.gameObject.SetActive(false);
            retrogradePointer.gameObject.SetActive(false);
        }

        if (velocity != Vector3d.zero)
        {
            currentPointer.rotation = Quaternion.LookRotation(body.transform.forward);
            progradePointer.rotation = Quaternion.LookRotation((Vector3)velocity);
            retrogradePointer.rotation = Quaternion.LookRotation((Vector3)velocity);
        }

Test bloom on UI

Need direction indicators and maybe a command select wheel

Need to find or re implement a target selection system with an automatic SOI velocity selection option
this will help with landing system to when finding local body.